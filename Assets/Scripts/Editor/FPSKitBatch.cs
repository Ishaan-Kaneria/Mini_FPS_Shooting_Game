#if UNITY_EDITOR
using System;
using System.Collections.Generic;
using System.IO;
using UnityEditor;
using UnityEditor.Build;
using UnityEditor.Build.Reporting;
using UnityEditor.SceneManagement;
using UnityEngine;
using UnityEngine.AI;

namespace FPSKit.EditorTools
{
    /// <summary>
    /// Command-line entry points for the scene builder.
    ///
    /// The FPSKit menu items are private and BuildScene takes a theme name, so
    /// neither can be reached by Unity's -executeMethod, which only calls public
    /// static parameterless methods. These wrappers are that missing seam: they
    /// let CI or a headless shell rebuild scenes without opening the editor.
    ///
    /// Every entry point pushes its own exit code, because batchmode otherwise
    /// reports success even when a build threw -- a green CI run on a scene that
    /// never got written is worse than no CI at all.
    ///
    ///   Unity -batchmode -nographics -projectPath . \
    ///         -executeMethod FPSKit.EditorTools.FPSKitBatch.BuildAllThemes \
    ///         -logFile -
    ///
    ///   ... FPSKitBatch.BuildTheme -fpskitTheme "Mars Colony"
    /// </summary>
    public static class FPSKitBatch
    {
        /// <summary>Argument that names the theme for <see cref="BuildTheme"/>.</summary>
        private const string ThemeArg = "-fpskitTheme";

        /// <summary>Argument that overrides where <see cref="BuildWebGL"/> writes.</summary>
        private const string OutputArg = "-fpskitOutput";

        /// <summary>
        /// "-fpskitFallback false" drops the JavaScript decompressor, for a host that
        /// serves Content-Encoding itself. Defaults to keeping it.
        /// </summary>
        private const string FallbackArg = "-fpskitFallback";

        /// <summary>Turns a job that reports by default into one that acts.</summary>
        private const string ApplyArg = "-fpskitApply";

        /// <summary>Overrides the Android application id for one build.</summary>
        private const string AppIdArg = "-fpskitAppId";

        /// <summary>Marketing version ("1.2.0") and the integer Play files it under.</summary>
        private const string VersionArg = "-fpskitVersion";
        private const string VersionCodeArg = "-fpskitVersionCode";

        /// <summary>Build a sideloadable APK instead of the AAB Play wants.</summary>
        private const string ApkArg = "-fpskitApk";
        private const string DistrictsArg = "-fpskitDistricts";

        /// <summary>Prefixes for the throwaway scene copies that carry the touch layer.</summary>
        private const string WebStagingTag = "_WebGLStaging_";
        private const string AndroidStagingTag = "_AndroidStaging_";

        /// <summary>
        /// Folder name under Assets/WebGLTemplates that holds the page the build ships.
        /// </summary>
        private const string WebTemplateName = "FPSKit";

        /// <summary>
        /// Rebuilds and saves one scene per theme, registering each in Build
        /// Settings. Destructive: it overwrites every generated scene.
        /// </summary>
        /// <summary>The new cars into the saved desert, with no rebuild and no bake.</summary>
        public static void PatchDesertCars() { FPSKitCars.PatchDesert(); AssetDatabase.SaveAssets(); if (Application.isBatchMode) EditorApplication.Exit(0); }
        /// <summary>The saved desert's lamp, signal and sign poles knockable by a car, its bins loose, with no rebuild and no bake (FPSKitPoles).</summary>
        public static void PatchDesertPoles() { FPSKitPoles.PatchDesert(); AssetDatabase.SaveAssets(); if (Application.isBatchMode) EditorApplication.Exit(0); }

        public static void BuildAllThemes()
        {
            Run(() =>
            {
                foreach (var name in FPSKitThemes.Names)
                {
                    Debug.Log($"[FPSKitBatch] building \"{name}\"");
                    FPSKitSceneBuilder.BuildScene(name, askFirst: false);
                }

                Debug.Log($"[FPSKitBatch] built {FPSKitThemes.Names.Length} scenes");
            });
        }

        /// <summary>
        /// Rebuilds the single theme named by -fpskitTheme. Unknown names fail
        /// loudly rather than silently building nothing.
        /// </summary>
        public static void BuildTheme()
        {
            Run(() =>
            {
                string theme = ReadArg(ThemeArg);

                if (string.IsNullOrEmpty(theme))
                    throw new ArgumentException($"{ThemeArg} \"<theme name>\" is required.");

                if (Array.IndexOf(FPSKitThemes.Names, theme) < 0)
                    throw new ArgumentException(
                        $"Unknown theme \"{theme}\". Known: {string.Join(", ", FPSKitThemes.Names)}");

                Debug.Log($"[FPSKitBatch] building \"{theme}\"");
                FPSKitSceneBuilder.BuildScene(theme, askFirst: false);
            });
        }

        /// <summary>
        /// Rebuilds the dashboard scene, the arena catalog and the preview images, and
        /// registers the dashboard as scene 0 so the game boots into it.
        ///
        /// Run this after BuildAllThemes, not before: the previews are rendered from the
        /// arena scenes, so they can only be as current as the scenes are. Pass a real
        /// graphics device (UNITY_GRAPHICS=1) for screenshots -- without one it falls
        /// back to drawing each card from its theme's colours.
        /// </summary>
        public static void BuildDashboard()
        {
            Run(FPSKitMenuBuilder.Build);
        }

        /// <summary>
        /// Re-stamps the built-in numbers onto every EnemyArchetype asset.
        ///
        /// The roster assets are generated once and then left alone, so a retune written
        /// into FPSKitEnemyRoster.Configure does not reach them on its own -- this is how
        /// a change to the roster in code gets into the assets the game reads. Overwrites
        /// any Inspector tuning, by design.
        /// </summary>
        public static void ResetEnemyArchetypes()
        {
            Run(FPSKitEnemyRoster.ResetAll);
        }

        /// <summary>
        /// Rebuilds the enemy prefab -- body, wounds, blood, voice, death -- and the blood
        /// and voice assets it points at, without rebuilding an arena. Every scene holds the
        /// prefab by GUID, which saving over it keeps. -fpskitTheme picks the arena whose
        /// detection radius it is built with; the default is the one the prefab ships with.
        /// </summary>
        public static void RebuildEnemy()
        {
            Run(() =>
            {
                string theme = ReadArg(ThemeArg);
                if (string.IsNullOrEmpty(theme)) theme = "Industrial Warehouse";

                FPSKitSceneBuilder.RebuildEnemyPrefab(theme);
                Debug.Log($"[FPSKitBatch] rebuilt the enemy prefab against \"{theme}\"");
            });
        }

        /// <summary>
        /// Re-stamps the built-in curve onto every LevelSet asset.
        ///
        /// Exactly the same trap as the archetypes, and worth stating twice because the
        /// symptom is different: the level assets are generated once and then left alone,
        /// so retuning a clock or a star threshold in FPSKitLevels.Configure does not
        /// reach the assets the game reads until this is run. Overwrites any Inspector
        /// tuning, by design. Stars the player has already earned are untouched -- those
        /// live in PlayerPrefs, not in the asset.
        /// </summary>
        public static void ResetLevelSets()
        {
            Run(FPSKitLevels.ResetAll);
        }

        /// <summary>
        /// Re-stamps the built-in stock, prices and upgrade curves onto the store.
        ///
        /// The third of the same trap, for the same reason: the store assets are created
        /// once and then left alone, so a price changed in FPSKitStore.Configure does not
        /// reach the asset the game reads until this is run. Coins the player has earned
        /// and items they have bought live in PlayerPrefs and are never touched by it.
        /// </summary>
        public static void ResetStore()
        {
            Run(FPSKitStore.ResetAll);
        }

        /// <summary>
        /// Re-stamps the built-in zone order, the eight names and every story beat onto
        /// the campaign asset.
        ///
        /// The fifth of the same trap, and the one with the widest blast radius: the
        /// campaign decides what order the arenas are played in and which of them is
        /// locked, so a zone reordered in FPSKitCampaign.Configure and never reset is a
        /// story the code tells and the game does not. Stars the player has already
        /// earned are untouched.
        ///
        /// Run FPSKitBatch.ResetLevelSets after this if the order changed: the level
        /// difficulty curve is shifted by where an arena sits in the campaign, and it is
        /// stamped into the level sets rather than read from here at runtime.
        /// </summary>
        public static void ResetCampaign()
        {
            Run(FPSKitCampaign.ResetAll);
        }

        /// <summary>
        /// Re-applies the built-in values to every LevelTheme asset.
        ///
        /// The fourth of the same trap. A theme is generated once and then left alone --
        /// it is meant to be tuned in the Inspector and kept -- so reshaping an arena in
        /// FPSKitThemes.Configure does not reach the asset the scene builder reads until
        /// this has run, and the arena rebuilds exactly as it was. Overwrites any
        /// Inspector tuning, by design. Run it before BuildAllThemes, not after.
        /// </summary>
        public static void ResetThemes()
        {
            Run(() =>
            {
                FPSKitSceneBuilder.EnsureProjectTagsAndLayers();
                Debug.Log($"[FPSKitBatch] {FPSKitThemes.ResetAll()} theme asset(s) reset");
            });
        }

        /// <summary>
        /// Deletes generated materials nothing references.
        ///
        /// The material folder grows every time a theme colour is retuned: the builder
        /// names a material after its colour and reuses the asset at that path, so a new
        /// colour writes a new asset and the old one stays on disk, referenced by
        /// nothing and named closely enough to its replacement to look deliberate.
        ///
        /// Reports by default and deletes only with <c>-fpskitApply</c>, because it is
        /// the one maintenance job here that cannot be undone by re-running a builder.
        /// </summary>
        public static void PruneMaterials()
        {
            Run(() => FPSKitPrune.Prune(HasFlag(ApplyArg)));
        }

        /// <summary>
        /// Does nothing on purpose. Reaching it at all means every script in the
        /// project compiled, which is the cheapest pre-commit check there is.
        /// </summary>
        public static void CompileCheck()
        {
            Run(() => Debug.Log("[FPSKitBatch] compile check passed"));
        }

        /// <summary>
        /// Plays the game twice back to back and asserts the second run is as alive as
        /// the first. Delegates to <see cref="FPSKitPlayTest"/>, which drives play mode
        /// asynchronously and pushes its own exit code, so it must not go through Run.
        /// </summary>
        public static void VerifyReplay() => FPSKitPlayTest.VerifyReplay();

        /// <summary>
        /// Asserts every state-carrying static has a SubsystemRegistration reset hook.
        ///
        /// VerifyReplay catches a leaked static by watching the second run break, which
        /// means playing two full sessions. This catches the same mistake structurally
        /// in seconds and without entering play mode, so it is the cheap gate to run
        /// first: a new static with no hook fails here before it ever reaches a session.
        /// </summary>
        public static void VerifyStatics()
        {
            Run(() =>
            {
                var problems = FPSKitStaticProbe.Audit(out string report);
                Debug.Log(report);

                if (problems.Count > 0)
                    throw new Exception(
                        $"{problems.Count} static(s) without a reset hook: " +
                        string.Join("; ", problems));

                Debug.Log("[FPSKitBatch] static reset audit passed");
            });
        }

        /// <summary>
        /// Plays a level to both endings: failed on the clock with the arena full of
        /// enemies that cannot be reached, then cleared outright for three stars and an
        /// unlock. Delegates to <see cref="FPSKitLevelTest"/>, which drives play mode
        /// asynchronously and pushes its own exit code, so it must not go through Run.
        /// </summary>
        public static void VerifyLevels() => FPSKitLevelTest.VerifyLevels();

        /// <summary>
        /// Plays level one and asserts that it actually fights: armed, slower than the
        /// player, and able to land a hit on someone standing in the middle of it.
        /// </summary>
        public static void VerifyCombat() => FPSKitCombatTest.VerifyCombat();

        /// <summary>
        /// Attacking never moves the player: every strike and a burst of fire, standing,
        /// walking, jogging and sprinting, with and without a target in reach, against the
        /// motor's own velocity. Report in Build/MeleeMotion/report.txt.
        /// </summary>
        public static void VerifyMeleeMotion() => FPSKitMeleeMotionTest.Batch();

        /// <summary>
        /// The melee rules: line of sight and reach at impact, AttackStarted/Landed/Missed and their
        /// noise, the queue across a pause, a crowd past the old collider buffer, the kick's fallback
        /// shove. Report in Build/MeleeRules/report.txt.
        /// </summary>
        public static void VerifyMeleeRules() => FPSKitMeleeRulesTest.Batch();

        /// <summary>
        /// The grab and punch (MeleeGrapple): face to face the press takes the enemy by the head with the rifle onto the
        /// back, he is held in front and follows the player's turn, the punches to the face land on their frame and never
        /// finish him, the overhand does, the hold breaks when idle, an elite only when hurt, never a boss; the hook to the
        /// belly folds him over and the next press takes him bent. Report in Build/Grapple/report.txt.
        /// </summary>
        public static void VerifyGrapple() => FPSKitGrappleTest.Batch();

        /// <summary>Bakes the saved desert scene's adaptive probe volumes (FPSKitTownGI); needs UNITY_GRAPHICS=1 for the GPU.</summary>
        public static void BakeDesertLight() => FPSKitTownGI.BatchBakeSaved();

        /// <summary>The desert's lighting stripped and rebuilt from FPSKitDesertLighting's layers, on the saved scenes (no rebuild).</summary>
        public static void RelightDesert() => Run(FPSKitDesertLighting.BatchRelight);

        /// <summary>The civilians' prefabs and animator rebuilt in place (the enemies' body systems on them), no town rebuild.</summary>
        /// <summary>The hand-made cars' models made readable, so they dent (CarDents).</summary>
        public static void ReadablePackCars() => Run(() => Debug.Log($"[FPSKit] pack car models made readable: {FPSKitCars.MakePackCarsReadable()}"));

        public static void RebuildCivilians() => Run(() => Debug.Log($"[FPSKit] civilians rebuilt: {FPSKitSceneBuilder.RebuildCivilianPrefabs()} prefabs"));

        /// <summary>The saved desert scene's whole light baked again: the people's light probes, then the adaptive probe
        /// volumes (FPSKitSceneBuilder.BakeSavedTownProbes). UNITY_GRAPHICS=1 and -force-vulkan, about ten minutes.</summary>
        public static void BakeDesertProbes() => Run(FPSKitSceneBuilder.BakeSavedTownProbes);

        /// <summary>The saved desert scene's occlusion culling baked again (FPSKitTownOcclusion), and saved.</summary>
        public static void BakeDesertOcclusion() => Run(() =>
        {
            var scene = UnityEditor.SceneManagement.EditorSceneManager.OpenScene(FPSKitTownGI.DesertScene, UnityEditor.SceneManagement.OpenSceneMode.Single);
            if (!FPSKitTownOcclusion.Bake()) throw new System.Exception("occlusion bake failed");
            UnityEditor.SceneManagement.EditorSceneManager.SaveScene(scene, FPSKitTownGI.DesertScene);
        });

        /// <summary>The saved desert scene's lights made honest for the baked light (FPSKitTownGI.ApplyRealLightLook).</summary>
        public static void DesertRealLightLook() => FPSKitTownGI.BatchLookSaved();

        /// <summary>The realism audit of an arena (FPSKitRealismAudit): -fpskitTheme "Desert Outpost", -fpskitRealismTop 20.
        /// Needs a graphics device: UNITY_GRAPHICS=1.</summary>
        public static void AuditRealism() => FPSKitRealismAudit.Batch();

        /// <summary>
        /// The face damage shapes made in Blender (Tools/blender/face_damage_keys.py) copied onto the game's head mesh for
        /// FacialDamageHandler: Assets/FPSKit_Generated/Resources/FaceDamage/SK_Military_Head1.asset.
        /// </summary>
        public static void BakeFaceDamage()
        {
            try
            {
                Debug.Log("[FPSKitBatch] " + FPSKitFaceDamage.Bake());
                Exit(0);
            }
            catch (System.Exception e)
            {
                Debug.LogError("[FPSKitBatch] FAILED: face damage bake: " + e.Message);
                Exit(1);
            }
        }

        /// <summary>
        /// How many frames the kick's own leg hides over half of the enemy being kicked, in first
        /// person. Needs UNITY_GRAPHICS=1. Report and contact sheet in Build/KickView.
        /// </summary>
        public static void VerifyKickView() => FPSKitKickViewTest.Batch();

        /// <summary>
        /// An aware enemy's face points at the player's eyes: 1, 3, 10 and 30 m, left, right, above and
        /// below; median angle under 5 degrees once turned. Report (and pictures with UNITY_GRAPHICS=1)
        /// in Build/FaceTest.
        /// </summary>
        public static void VerifyFace() => FPSKitFaceTest.Batch();

        /// <summary>
        /// What keyframe reduction loses on the enemy's Mixamo clips: none, Unity's default and the importer's
        /// minimal setting, memory and the stray from uncompressed on every bone. Build/ClipCompression.
        /// </summary>
        public static void VerifyClipCompression() => FPSKitClipCompression.Run();

        /// <summary>Every transition blend in the soldier's and the player body's controllers, in seconds: no cuts, no mush. Build/BlendAudit.</summary>
        public static void VerifyBlends() => FPSKitBlendAudit.Run();

        /// <summary>
        /// The first-person view's motion: bob by gait, footstep timing, landing, the same script at 30, 60
        /// and 144 fps, and jitter. Build/EyeCam.
        /// </summary>
        public static void VerifyEyeCam() => FPSKitEyeCamTest.Batch();

        /// <summary>
        /// Fists when out of ammo: reload with a reserve, one drop single and automatic, nothing answers the trigger
        /// disarmed, the fists and the HUD, picking up (touch, an enemy's rifle with its rounds, a swap), ammo boxes
        /// near and far, the bindings and the saved loadout. Build/Fists.
        /// </summary>
        public static void VerifyFists() => FPSKitFistsTest.Batch();

        /// <summary>Desert Outpost's zone spawns in play: no leash warning, arrivals at the zones (FPSKitDesertSpawnTest).</summary>
        public static void VerifyDesertSpawns() => FPSKitDesertSpawnTest.Run();

        /// <summary>The Low Poly Shooter Pack's first-person motion baked for our arms (Resources/FirstPersonClips). Build/FirstPersonClips.</summary>
        public static void BakeFirstPersonClips() => Run(FPSKitFirstPersonClips.Bake);

        /// <summary>A release Linux build of the menu and Desert Outpost for SmoothProbe (-fpskitsmooth &lt;report&gt;). Build/Perf/smooth.</summary>
        public static void BuildSmoothPlayer() => Run(FPSKitPerfBuild.BuildSmooth);

        /// <summary>What makes Unity log "Invalid worldAABB": every object in a scene with bounds that are not finite or are
        /// absurdly large (FPSKitBoundsCheck). -fpskitTheme picks the arena (Desert Outpost).</summary>
        public static void FindInvalidBounds() => FPSKitBoundsCheck.Batch();

        /// <summary>The menu and Desert Outpost as a development build, Build/Perf/desertdev (FrameCostProbe reads the passes there).</summary>
        public static void BuildDesertDevPlayer() => Run(FPSKitPerfBuild.BuildDesertDev);

        /// <summary>Writes any missing tuning asset under FPSKit_Generated/Resources (FPSKit > Settings > Ensure Runtime Settings).</summary>
        public static void EnsureRuntimeSettings() => Run(FPSKitRuntimeSettings.Ensure);

        /// <summary>The desert town: famous locations reachable, no roof islands, civilians/traffic/cars/technicals wired (FPSKitTownTest).</summary>
        public static void VerifyTown() => FPSKitTownTest.VerifyTown();

        /// <summary>A round's strike in the desert town is drawn for what it struck, and endless firing stays in its pools (FPSKitImpactTest).</summary>
        public static void VerifyImpacts() => FPSKitImpactTest.VerifyImpacts();

        /// <summary>The desert town's assets made ready for URP (FPSKitTownAssets). -fpskitApply rebuilds every prefab.</summary>
        public static void PrepareTownAssets() => Run(() => FPSKitTownAssets.Prepare(HasFlag("-fpskitApply")));

        /// <summary>Sizes of every prefab the town places, to Build/TownProbe.txt (FPSKitTownAssets.Probe).</summary>
        public static void ProbeTownAssets() => Run(() =>
        {
            FPSKitTownAssets.Prepare();
            FPSKitTownAssets.Probe("Build/TownProbe.txt");
        });

        /// <summary>
        /// A dead enemy's gun rests on the ground: rigged and plain bodies, concrete, wood, sand and
        /// slopes, six orientations; mesh-to-surface gap and jitter once settled. Report and (with
        /// UNITY_GRAPHICS=1) close-ups in Build/GunDrop.
        /// </summary>
        public static void VerifyGunDrop() => FPSKitGunDropTest.Batch();

        /// <summary>
        /// The get-up, frame by frame: one enemy kicked over and over (10 falls; -fpskitFalls N for
        /// more), sampled once per game frame, failing on any bone, pelvis or root pop that is not the
        /// clip's own motion. Report in Build/GetUpProbe/report.txt.
        /// </summary>
        public static void VerifyGetUp() => FPSKitGetUpProbe.Batch();

        /// <summary>
        /// Wounds, blood, voices and deaths: a leg shot limps then floors an enemy, a gun
        /// arm shot disarms it, a headshot kills a grunt and not a boss, a kill ragdolls
        /// the body the way the killing hit says.
        /// </summary>
        public static void VerifyWounds() => FPSKitWoundTest.VerifyWounds();

        /// <summary>
        /// Photographs the enemy walking, limping, crawling, shooting and dying, into
        /// -fpskitOut (default Build/Enemies). Needs UNITY_GRAPHICS=1.
        /// </summary>
        public static void CaptureEnemies() => FPSKitEnemyShots.Capture(ReadArg("-fpskitOut"));

        /// <summary>
        /// Photographs the player's gun at rest, through a reload and through the rifle-butt
        /// strike, into -fpskitOut (default Build/ViewModel). Needs UNITY_GRAPHICS=1.
        /// </summary>
        public static void CaptureViewModel() => FPSKitViewModelShots.Capture(ReadArg("-fpskitOut"));

        /// <summary>The rigged Survivalist enemy over Enemy.prefab (FPSKit > Enemy > Build Rigged Soldier).</summary>
        public static void BuildRiggedSoldier() => Run(FPSKitRiggedSoldier.Build);

        /// <summary>The first-person arms, legs and guns (FPSKit > View Models > Build).</summary>
        public static void BuildViewModels() => Run(FPSKitViewModels.Build);

        /// <summary>The first-person arms alone (FP_Arms); no gun is remade.</summary>
        public static void BuildFirstPersonArms() => Run(FPSKitViewModels.BuildArms);

        /// <summary>The first-person arms and body alone (FP_Arms, FP_Body); no gun is remade.</summary>
        public static void BuildPlayerBody() => Run(FPSKitViewModels.BuildArmsAndBody);

        /// <summary>The player's own body (FPSKit > Player > Build Body): legs, trunk, kick and shadow.</summary>
        public static void BuildPlayerTrunk() => Run(FPSKitPlayerBody.Build);

        /// <summary>
        /// Plays the loop the player sees: dashboard, into an arena, quit, back to the
        /// dashboard with the run recorded.
        /// </summary>
        public static void VerifyFlow() => FPSKitFlowTest.VerifyFlow();

        /// <summary>
        /// The Input System layer, with virtual devices: every preset bound, every prompt
        /// drawn, pad and keyboard switching, B backing out, the mouse rule. Play mode.
        /// </summary>
        public static void VerifyInput() => FPSKitInputTest.VerifyInput();

        /// <summary>
        /// Plays the dashboard, settings and an arena as a PC, iPhone 15, Pixel 7 and iPad,
        /// renders each at its resolution, and fails on a touch target under 48dp, a button
        /// over the crosshair or a control outside the safe area. Needs UNITY_GRAPHICS=1.
        /// </summary>
        public static void CaptureDevices() => FPSKitDeviceShots.Capture();

        /// <summary>
        /// Checks every open-zone arena for the failures that are invisible in a build:
        /// a gorge that does not block, banks that are not joined, spawn points off the
        /// navmesh and water that is not lethal. Edit mode, so it costs seconds.
        /// </summary>
        /// <summary>Set by a caller driving a check inside an open editor (the MCP): the checks then report through the console and leave the editor running.</summary>
        public static bool KeepEditorOpen;

        /// <summary>Every check ends here. Batch runs exit with the code; an interactive editor must never be closed by a check.</summary>
        public static void Exit(int code)
        {
            if (!KeepEditorOpen && Application.isBatchMode) EditorApplication.Exit(code);
        }

        public static void VerifyZone() => FPSKitZoneTest.VerifyZone();

        /// <summary>
        /// Renders a built arena from a few fixed viewpoints, for looking at what the
        /// builder actually produced. Needs a real graphics device:
        ///
        ///   UNITY_GRAPHICS=1 Tools/unity-batch.sh FPSKitBatch.CaptureViews \
        ///       -fpskitTheme "Desert Outpost" -fpskitOut Build/Views
        /// </summary>
        public static void CaptureViews() => FPSKitViews.Capture();

        /// <summary>
        /// Checks that a dune arena's ground has a shape, that the shape is drivable, and
        /// that it is smooth at the scale a wheel feels.
        ///
        ///   Tools/unity-batch.sh FPSKitBatch.VerifyTerrain
        /// </summary>
        public static void VerifyTerrain() => FPSKitTerrainTest.VerifyTerrain();

        /// <summary>
        /// Checks that the navmesh every arena bakes is joined to where the player
        /// starts, so an enemy placed on it can actually arrive.
        ///
        /// This is the only check that catches a sealed building, a container roof or a
        /// walkway whose stair faces the wrong way -- all of which bake, none of which
        /// errors, and every one of which is an enemy standing still for a whole level.
        ///
        ///   Tools/unity-batch.sh FPSKitBatch.VerifyReach
        /// </summary>
        public static void VerifyReach() => FPSKitReachTest.VerifyReach();

        /// <summary>
        /// Opens the fairground and checks its saved walkways: one connected piece of paving, with
        /// paving at every entrance marker. Read from the scene, not from the builder's plan.
        /// </summary>
        public static void VerifyWalkways() => FPSKitWalkwayTest.VerifyWalkways();

        /// <summary>
        /// Plays the economy end to end: coins earned by killing, spent in the store, and
        /// carried into a level as a better gun and a bomb that goes off where it was
        /// aimed.
        /// </summary>
        public static void VerifyStore() => FPSKitStoreTest.VerifyStore();

        /// <summary>
        /// Plays every objective in a real arena: each one must arm, say what it wants,
        /// and place whatever it claims to have marked -- and the last pass proves that
        /// an objective which can never be satisfied still lets the clock end the level,
        /// which is the invariant the whole feature is allowed to exist under.
        /// </summary>
        public static void VerifyObjectives() => FPSKitObjectiveTest.VerifyObjectives();

        /// <summary>The open world in a district: no clock, solo host up, population capped, death respawns at a cost, leaving banks and saves.</summary>
        public static void VerifyWorldFlow() => FPSKitWorldFlowTest.VerifyWorldFlow();

        /// <summary>CONTINUE through a full quit: session A (deaths around an autosave, then quit), in its own process.</summary>
        public static void VerifyContinueA() => FPSKitContinueTest.SessionA();

        /// <summary>CONTINUE through a full quit: session B (relaunch, CONTINUE from the menu), in a new process after A.</summary>
        public static void VerifyContinueB() => FPSKitContinueTest.SessionB();

        /// <summary>Puts back his save and wallet if a continue test was cut short.</summary>
        public static void RestoreContinueBackup() { FPSKitContinueTest.Restore(); EditorApplication.Exit(0); }

        /// <summary>Phase 2b prototype: cuts a 2 x 2 patch of 256 m tiles from the saved desert into Assets/FPSKit_Generated/Stream (-fpskitPatch "x,z").</summary>
        public static void BuildDesertStreamPatch()
        {
            var patch = new Vector2(-256f, -256f);
            string arg = ReadArg("-fpskitPatch");
            if (!string.IsNullOrEmpty(arg))
            {
                var parts = arg.Split(',');
                patch = new Vector2(float.Parse(parts[0], System.Globalization.CultureInfo.InvariantCulture), float.Parse(parts[1], System.Globalization.CultureInfo.InvariantCulture));
            }
            try { FPSKitStreamSlice.Build(patch); EditorApplication.Exit(0); }
            catch (System.Exception e) { Debug.LogError($"[FPSKitBatch] FAILED: {e}"); EditorApplication.Exit(1); }
        }

        /// <summary>Walks the streamed patch: every edge and the corner both ways, save/reload, a return trip after an origin shift.</summary>
        public static void VerifyDesertStream() => FPSKitStreamTest.VerifyStream();
        public static void VerifyDesertStreamIntegrated() => FPSKitStreamTest.VerifyStreamIntegrated();

        /// <summary>Build Settings registration of the git-ignored stream patch and the pre-build scene check (FPSKitSceneRegistry).</summary>
        public static void VerifySceneRegistry() => Run(FPSKitSceneRegistry.Verify);

        /// <summary>G1.1: C# grid names and key seeds equal Python's on WorldPlan/fixtures/g1_vectors.json; the approved map imports clean.</summary>
        public static void VerifyWorldGenSeeds() => Exit(FPSKitWorldGenTest.Seeds());

        /// <summary>G1.2-G1.3: the generation framework tests 1-10 (on copies under Temp/WorldGenTests) and the 1/2/4-worker timings.</summary>
        public static void VerifyWorldGen() => Exit(FPSKitWorldGenTest.Framework());

        /// <summary>G1.3 real-kill recovery, two processes (Tools/worldgen-kill-test.sh): -fpskitPhase kill|resume -fpskitAfter N.</summary>
        public static void WorldGenKill()
        {
            int after = int.TryParse(ReadArg("-fpskitAfter"), out var n) ? n : 70;
            Exit(FPSKitWorldGenTest.Kill(ReadArg("-fpskitPhase") ?? "resume", after));
        }

        /// <summary>G1.4: builds the per-tile meshes of the first neighbourhood from the published generation (FPSKitWorldGenTiles).</summary>
        public static void BuildWorldTiles() => Exit(FPSKitWorldGenTiles.Build());

        /// <summary>G2: terrain + water for the 3 x 3 Kesar tiles, both terrain approaches (A Unity Terrain, B mesh chunks), validation, measurements and preview dumps (FPSKitWorldGenG2).</summary>
        public static void VerifyWorldGenG2() => Exit(FPSKitWorldGenG2.Verify());

        /// <summary>G3a: roads, streets, footways, the bridge, the lane and walking graphs for the 3 x 3 Kesar tiles; street tiles
        /// added to copies of both G2 scenes; checks G3A-01..23 (FPSKitWorldGenG3a). Needs VerifyWorldGenG2 earlier in the same job.</summary>
        public static void VerifyWorldGenG3a() => Exit(FPSKitWorldGenG3a.Verify());

        /// <summary>G3b placements (approved 2026-12-14): designs in their slots, WORLD-004 placeholders, plinths, edits and swaps,
        /// Save v2 building state, visibility with buildings; builds WorldG3b_B_MeshChunks. Needs VerifyWorldGenG2 and
        /// VerifyWorldGenG3a earlier in the same job. Report Build/WorldGen/g3b/g3b-report.json.</summary>
        public static void VerifyWorldGenG3b() => Exit(FPSKitWorldGenG3b.Verify());

        /// <summary>D Shop-House optimisation pilot (2026-12-14): optimised asset, test scene, CPU measurements, correctness.
        /// Report Build/DPilot/d-pilot-report.json. No other building type is optimised (his stop rule).</summary>
        public static void VerifyDPilot() => Exit(FPSKitDPilot.Verify());

        /// <summary>FP1.1 (approved 2026-12-15): what the D variants and the family home are made of (renderers, sub-meshes,
        /// materials, textures), CPU only. Report Build/FP1/fp1-inventory.json. Needs the G3b world buildings.</summary>
        public static void InventoryFp1Buildings() => Exit(FPSKitFp1Buildings.Inventory());

        /// <summary>FP1.1a: the pharmacy alone (heaviest D variant) against its budget; a miss stops FP1.1 (his rule 2026-12-15).
        /// Report Build/FP1/fp1-buildings-pharmacy.json, pictures Build/FP1/views/.</summary>
        public static void VerifyFp1Pharmacy() => Exit(FPSKitFp1Buildings.Verify("pharmacy", FPSKitFp1Buildings.Pharmacy));

        /// <summary>FP1.1 whole: the pharmacy first (a miss stops the run), the family home, the other D variants, and the stand-ins
        /// of the types that stay unoptimised. Report Build/FP1/fp1-buildings-all.json.</summary>
        public static void VerifyFp1Buildings() => Exit(FPSKitFp1Buildings.Verify("all"));

        /// <summary>The stand-ins' second pass (his Stop A decisions, 2026-12-15) and the same facades for the D variants' and the family
        /// home's distance versions; full-detail models are not rebuilt. Report Build/FP1/fp1-buildings-standins.json.</summary>
        public static void VerifyFp1StandIns() => Exit(FPSKitFp1Buildings.VerifyStandIns());

        /// <summary>The Kesar scene (2026-12-15): the one command that makes all of it, again from scratch with -fpskitFresh.</summary>
        public static void RebuildKesarTrial() { FPSKitKesar.Trial = true; RebuildKesar(); }
        /// <summary>The trial copy with the 22 finished buildings (2026-12-16): the same checks on it. Reports in Build/KesarTrial.</summary>
        public static void VerifyKesarTrialData() { FPSKitKesar.Trial = true; VerifyKesarData(); }
        public static void VerifyKesarTrialWalk() { FPSKitKesar.Trial = true; VerifyKesarWalk(); }
        public static void BuildKesarTrialLinux() { FPSKitKesar.Trial = true; Exit(FPSKitKesar.BuildLinux(ReadArg("-fpskitOut") ?? "Build/KesarTrial/Linux")); }
        /// <summary>A player of his present scene, scenes untouched, with the tour's comparison views: the "before" of the trial.</summary>
        public static void BuildKesarBefore() { FPSKitKesar.Trial = false; Exit(FPSKitKesar.BuildLinux("Build/KesarTrial/Before")); }
        public static void RebuildKesar() => Exit(FPSKitKesar.Rebuild(System.Environment.CommandLine.Contains("-fpskitFresh")));
        /// <summary>Only Kesar's streets, made again and checked (2026-12-17). Report Build/Kesar/kesar-roads.txt.</summary>
        public static void RebuildKesarRoads() => Exit(FPSKitKesar.RebuildRoads());
        public static void RebuildKesarFresh() => Exit(FPSKitKesar.Rebuild(true));
        /// <summary>Rebuilds agree, his changes survive, a type can be swapped without touching a scene. Report Build/Kesar/kesar-data.txt.</summary>
        public static void VerifyKesarData() => Exit(FPSKitKesarTest.VerifyData());
        /// <summary>Plays the scene: the round walk, every tile edge, memory, every door, the area's edge. Report Build/Kesar/kesar-walk.txt.</summary>
        public static void VerifyKesarRoofs() { FPSKitKesarTest.RoofsOnly = true; FPSKitKesarTest.VerifyWalk(); }
        public static void VerifyKesarWalk() => FPSKitKesarTest.VerifyWalk();
        /// <summary>Measures only: the walk check's routes, who or what holds the player up and for how long. Report Build/Kesar/kesar-walk.txt.</summary>
        public static void MeasureKesarStops() { FPSKitKesarTest.StopsOnly = true; FPSKitKesarTest.VerifyWalk(); }
        /// <summary>FP1.4 step 2: the four approved citizens as Humanoid prefabs (Resources/KesarPeople). Report Build/KesarPeople/people.txt.</summary>
        public static void BuildKesarPeople() => Exit(FPSKitKesarPeople.Build());
        /// <summary>The citizens: Humanoid, 64 bones, the approved triangles per level, maps 512 compressed with mips, wound links off. Report Build/KesarPeople/verify.txt.</summary>
        public static void VerifyKesarPeople() => Exit(FPSKitKesarPeople.Verify());
        /// <summary>FP1.4 step 3: Kesar's walkers played on every tier (pavements, zebras, doors, view, haze, tiles, origin, host, fear, harm). Report Build/Kesar/kesar-walkers.txt.</summary>
        public static void VerifyKesarWalkers() => FPSKitKesarWalkersTest.Verify();
        /// <summary>Only the bazaar arrival, three rounds on every tier, each round its own seed (his bar, 2026-12-21). Report Build/Kesar/kesar-arrival.txt.</summary>
        public static void VerifyKesarArrival() => FPSKitKesarWalkersTest.VerifyArrival();
        /// <summary>Where people can appear: every street, the bazaar's south, middle and north, its doors, the side streets. Report Build/Kesar/kesar-places.txt.</summary>
        public static void VerifyKesarPlaces() => FPSKitKesarPlacesTest.Verify();
        /// <summary>The passers-by's processor time with 4, 8, 16 and 24 on High. Report Build/Kesar/kesar-people-cost.txt.</summary>
        public static void MeasureKesarPeopleCost() => FPSKitKesarPeopleCost.Measure();
        /// <summary>M3 workstream C: 16-64 people at the bazaar, a residential street and a quiet edge, density by place off and on, each count after a zero-people baseline. Report Build/Kesar/kesar-people-counts.json and .md.</summary>
        public static void MeasureKesarPeopleCounts() => FPSKitKesarPeopleCost.MeasureCounts();
        /// <summary>Lane B: the sky, sun, haze and weather numbers, headless (prints [KesarSky] ALL PASS).</summary>
        public static void VerifyKesarSky() => FPSKitKesar.VerifySky();
        /// <summary>Lane B4: writes Docs/direction/b/streetlights_provisional.json (provisional lamp places, nothing placed in a scene).</summary>
        public static void KesarStreetLights() => FPSKitKesar.StreetLights();
        /// <summary>Workstream C3 (NPC-011 proposed): people and cars, KV-00..12 (writes Build/Kesar/kesar-cars.txt).</summary>
        public static void VerifyKesarCars() => FPSKitKesarWalkersCars.Verify();
        /// <summary>Ishaan 2026-12-25 (Codex's review of a002b79a): the car-contact classification fed exact motion, no play mode. Each case
        /// is one the first version got wrong or could: a faster walker into a moving car, a stopped car already touching someone that then
        /// creeps into them below 0.05 m/s, penetration growing through one long touch; and the two that must stay apart from a strike.</summary>
        public static void VerifyKesarContactRules()
        {
            int fail = 0; float dt = 1f / 60f;
            void Case(string id, string what, System.Func<KesarCarBrain.Touch, bool> run, string want)
            {
                var t = new KesarCarBrain.Touch(); bool ok = run(t) && t.Kind == want;
                Debug.Log($"[Kesar] {(ok ? "PASS" : "FAIL")} {id} {what}: {t.Kind} (car pushed {t.carPush * 100f:0.0} cm, they came {t.theyPush * 100f:0.0} cm; wanted {want})");
                if (!ok) fail++;
            }
            // a car at 1 m/s, the walker coming at 2 m/s: both close, the car's share alone is over 1 cm in 0.2 s
            Case("KCR-01", "moving car, faster walker coming into it", t => { bool hit = false; for (int i = 0; i < 12; i++) hit |= t.Step(1f, 2f * dt, dt); return hit; }, "mutual closing");
            // touching while stopped for 2 s, then creeping at 0.03 m/s for 1 s: 3 cm into them
            Case("KCR-02", "stopped car already touching, then creeps at 0.03 m/s", t => { for (int i = 0; i < 120; i++) if (t.Step(0f, 0f, dt)) return false; bool hit = false; for (int i = 0; i < 60; i++) hit |= t.Step(0.03f, 0f, dt); return hit; }, "car into them");
            // 0.01 m/s for 1.2 s: 1.2 cm, a strike far below 0.05 m/s
            Case("KCR-03", "a car creeping at 0.01 m/s into someone", t => { bool hit = false; for (int i = 0; i < 72; i++) hit |= t.Step(0.01f, 0f, dt); return hit; }, "car into them");
            // a long touch: the walker pushing in first, then the car adding 0.4 cm a second for 3 s
            Case("KCR-04", "penetration growing through one long touch", t => { for (int i = 0; i < 30; i++) t.Step(0f, 0.5f * dt, dt); bool hit = false; for (int i = 0; i < 180; i++) hit |= t.Step(0.004f, 0f, dt); return hit; }, "mutual closing");
            Case("KCR-05", "walker walks into a stopped car", t => { for (int i = 0; i < 30; i++) if (t.Step(0f, 1f * dt, dt)) return false; return true; }, "walked into the car");
            Case("KCR-06", "a car pulling away from someone touching its rear", t => { for (int i = 0; i < 60; i++) if (t.Step(-1f, 0f, dt)) return false; return true; }, "resting");
            Case("KCR-07", "resting contact, nobody moving", t => { for (int i = 0; i < 60; i++) if (t.Step(0f, 0f, dt)) return false; return true; }, "resting");
            Debug.Log($"[Kesar] contact rules: {7 - fail} passed, {fail} failed");
            Exit(fail == 0 ? 0 : 1);
        }
        /// <summary>FP1.4b: solid people. Every contact case at 15, 30 and 60 frames a second. Report Build/Kesar/kesar-contact.txt.</summary>
        public static void VerifyKesarContact() => FPSKitKesarContactTest.Verify();
        /// <summary>FP1.5: the files of Kesar's save, stopped at every step and damaged in every way. Report Build/Kesar/kesar-save.txt.</summary>
        public static void VerifyKesarSave() => Exit(FPSKitKesarSaveTest.Verify());
        /// <summary>FP1.5: the places Tools/Cloud/remote/kesar-save.sh stands at in the built game. Writes Build/Kesar/save-spots.json.</summary>
        public static void MakeKesarSaveSpots() => Exit(FPSKitKesarSaveTest.MakeSpots());
        public static void BuildKesarLinux() => Exit(FPSKitKesar.BuildLinux(ReadArg("-fpskitOut") ?? "Build/Kesar/Linux", System.Array.IndexOf(System.Environment.GetCommandLineArgs(), "-fpskitRelease") >= 0));
        /// <summary>The demo's Windows build, on the Studio (install-windows.sh first). -fpskitRelease: not a development build.</summary>
        public static void BuildKesarWindows() => Exit(FPSKitKesar.BuildWindows(ReadArg("-fpskitOut") ?? "Build/Kesar/Windows", System.Array.IndexOf(System.Environment.GetCommandLineArgs(), "-fpskitRelease") >= 0));

        /// <summary>G4 (2026-12-14): world collision, per-tile navmeshes and seam links, entrances, pedestrian routes, basic
        /// vegetation, roads on terrain. Run VerifyWorldGenG2, VerifyWorldGenG3a and VerifyWorldGenG3b first in the same job.</summary>
        public static void VerifyWorldGenG4() => Exit(FPSKitWorldGenG4.Verify());

        /// <summary>The pilot scene as a Linux player with collision prebaking forced off or on for that build only (the project
        /// setting is restored); -fpskitOut the folder. For the prebake comparison (his item 3).</summary>
        public static void BuildDPilotLinuxPrebakeOff() => Exit(FPSKitDPilot.BuildLinux(ReadArg("-fpskitOut") ?? "Build/DPilot", "prebake-off", false));
        public static void BuildDPilotLinuxPrebakeOn() => Exit(FPSKitDPilot.BuildLinux(ReadArg("-fpskitOut") ?? "Build/DPilot", "prebake-on", true));

        /// <summary>The pilot APK for his spare phone (development build, own app id, debug-signed); never installed by any tool.</summary>
        public static void BuildDPilotAndroid() => Exit(FPSKitDPilot.BuildAndroid(ReadArg("-fpskitOut") ?? "Build/DPilot"));
        /// <summary>The D pilot for Firebase Test Lab (game loop): Build/DPilot/DPilot-testlab.apk (his request 2026-12-14).</summary>
        public static void BuildDPilotAndroidTestLab() => Exit(FPSKitDPilot.BuildAndroidTestLab(ReadArg("-fpskitOut") ?? "Build/DPilot"));

        /// <summary>Save v2 on isolated data (Temp/SaveV2Test): store, interrupted writes, migration, rollback, NPC-006,
        /// ITEM-004, IDENTITY-004. Never touches the real save. Report Build/SaveV2/save-v2-report.json.</summary>
        public static void VerifySaveV2() => Exit(FPSKitSaveV2Test.Verify());

        /// <summary>G2 graphical benchmark player (Linux x86_64) holding both G2 scenes; needs VerifyWorldGenG2 earlier in
        /// the same job (the scenes are git-ignored output). -fpskitOut dir. Built on the Studio; run on the laptop only
        /// with Ishaan's approval, through Tools/g2-bench.sh.</summary>
        public static void BuildG2Bench()
        {
            // the G3a scenes (G2 ground plus street tiles) go in too when VerifyWorldGenG3a ran earlier in the job: -fpskitBenchStage G3a
            var scenes = System.Linq.Enumerable.ToArray(System.Linq.Enumerable.Concat(new[] { FPSKitWorldGenG2.SceneB, FPSKitWorldGenG2.SceneA },
                System.Linq.Enumerable.Where(new[] { FPSKitWorldGenG3a.SceneB, FPSKitWorldGenG3a.SceneA }, File.Exists)));
            var missing = System.Linq.Enumerable.ToArray(System.Linq.Enumerable.Where(scenes, x => !File.Exists(x)));
            if (missing.Length > 0) { Debug.LogError("[G2Bench] missing " + string.Join(", ", missing) + ": run FPSKitBatch.VerifyWorldGenG2 first in the same job"); Exit(1); return; }
            string dir = ReadArg("-fpskitOut") ?? "Build/G2Bench";
            Directory.CreateDirectory(dir);
            var report = UnityEditor.BuildPipeline.BuildPlayer(new UnityEditor.BuildPlayerOptions
            {
                scenes = scenes, locationPathName = Path.Combine(dir, "FPSKitG2Bench.x86_64"),
                target = UnityEditor.BuildTarget.StandaloneLinux64, targetGroup = UnityEditor.BuildTargetGroup.Standalone, options = UnityEditor.BuildOptions.None,
            });
            var sm = report.summary;
            Debug.Log($"[G2Bench] build {sm.result}: {sm.totalSize / 1048576f:0.0} MB, {sm.totalTime.TotalSeconds:0} s -> {dir}");
            Exit(sm.result == UnityEditor.Build.Reporting.BuildResult.Succeeded ? 0 : 1);
        }

        /// <summary>G1.4 laptop walk over the generated tiles. ONLY when Ishaan picks the time (graphics, mains, cool laptop).</summary>
        public static void MeasureWorldTiles() => FPSKitWorldGenTiles.MeasureWalk();

        /// <summary>M1.5: the small headless Linux player that Tools/net-test.sh runs as hosts and clients (FPSKitNetTest).</summary>
        public static void BuildNetTest() => Run(FPSKitNetTest.Build);

        /// <summary>The same walk on the whole desert, for the memory and frame-time comparison.</summary>
        public static void MeasureDesertBaseline() => FPSKitStreamTest.MeasureBaseline();

        /// <summary>M1.25: read-only project-wide asset cost audit (Build/AssetCost/summary.md + CSVs). Changes nothing.</summary>
        /// <summary>M1.25 pilot (needs UNITY_GRAPHICS=1): shared base, lighting census, before/after shots, reversible apply, optimised stream copies.</summary>
        public static void OptPilotRun()
        {
            try { FPSKitOptPilot.Run(); EditorApplication.Exit(0); }
            catch (System.Exception e) { Debug.LogException(e); EditorApplication.Exit(1); }
        }

        /// <summary>Puts back every setting the M1.25 pilot changed (Docs/optimisation/pilot_manifest.json).</summary>
        public static void OptPilotRevert()
        {
            try { FPSKitOptPilot.Revert(); EditorApplication.Exit(0); }
            catch (System.Exception e) { Debug.LogException(e); EditorApplication.Exit(1); }
        }

        /// <summary>Removes only the pilot's measure-only Standalone mirror; the Android overrides stay.</summary>
        public static void OptPilotRevertMirror()
        {
            try { FPSKitOptPilot.RevertMirror(); EditorApplication.Exit(0); }
            catch (System.Exception e) { Debug.LogException(e); EditorApplication.Exit(1); }
        }

        public static void BuildOptBench()
        {
            try { FPSKitPerfBuild.BuildOptBench(); EditorApplication.Exit(File.ReadAllText("Build/Perf/status_build_optbench.txt").StartsWith("done") ? 0 : 1); }
            catch (System.Exception e) { Debug.LogException(e); EditorApplication.Exit(1); }
        }

        public static void AuditAssetCost()
        {
            try { FPSKitAssetCostAudit.Run(); EditorApplication.Exit(0); }
            catch (System.Exception e) { Debug.LogException(e); EditorApplication.Exit(1); }
        }

        /// <summary>
        /// Opens every built arena and asks who fights in it: its own roster rather than
        /// every archetype in the project, its own zone's enemy in it, and no two arenas
        /// fielding the same list. Cheap -- no play mode, no graphics.
        /// </summary>
        public static void VerifyRosters() => FPSKitRosterTest.VerifyRosters();

        /// <summary>
        /// Plays a level and aims, throws and listens to a bomb: the ring has to follow
        /// the mouse smoothly across the whole throw range, a short throw has to land
        /// sooner than a long one, the bomb has to go off where the ring said, and the
        /// pin, the throw and the blast all have to be audible.
        /// </summary>
        public static void VerifyBomb() => FPSKitBombTest.VerifyBomb();

        /// <summary>
        /// Audits every binding in every control scheme for collisions and unbound
        /// actions, then plays a level and drives each action in turn: walk, sprint in
        /// all directions, crouch, jump, fire, reload and aim.
        /// </summary>
        public static void VerifyControls() => FPSKitControlsTest.VerifyControls();

        /// <summary>
        /// Builds the on-screen control layer into a real arena and asserts every part
        /// of it is present, wired and not overlapping.
        ///
        /// The touch layer is added only while staging a mobile build, so until this
        /// existed it was exercised by nothing until a player had the finished app. A
        /// control that failed to wire does not throw and does not log: it produces a
        /// game where the thumb does nothing, which a player cannot tell apart from the
        /// game having frozen.
        /// </summary>
        public static void VerifyTouch() => FPSKitTouchTest.VerifyTouch();

        /// <summary>
        /// Asserts every class of screen is laid out for the hands that are on it.
        ///
        /// Cheap -- it starts no play session and builds no scene, because the decision it
        /// checks is arithmetic over four readings. It is the regression test for a desktop
        /// that measured itself as a handset: the density a monitor reports sits below the
        /// floor the touch layer clamps to, so asking the touch layer substituted a phone's
        /// density and every desktop player lost the arena descriptions and the career
        /// panel to a layout meant for a thumb.
        /// </summary>
        public static void VerifyDevices() => Run(FPSKitDeviceTest.VerifyDevices);

        /// <summary>Renaming an arena carries stars, scores and best times to the new name, once.</summary>
        public static void VerifySaveRename() => Run(FPSKitSaveTest.VerifySaveRename);

        /// <summary>
        /// FPSKit > UI Kit > Import Fonts And Icons, headless. Run after rasterising new icons
        /// (Tools/rasterize-icons.py): the theme finds an icon by id in its own list, and a PNG
        /// on disk that is not in the list draws nothing and warns "no icon". The menu item
        /// itself never exits, so called directly with -executeMethod the editor idles forever.
        /// </summary>
        public static void ImportUiKit() => Run(FPSKitUIKit.ImportFontsAndIcons);

        /// <summary>Renders each store item's model for its card. Needs UNITY_GRAPHICS=1.</summary>
        public static void RenderStoreItems() => Run(FPSKitItemRenders.RenderAll);

        /// <summary>A saved HUD layout moves, sizes, fades and hides the real HUD, and lasts a restart.</summary>
        public static void VerifyHudLayout() => FPSKitHudLayoutTest.VerifyHudLayout();

        /// <summary>
        /// Builds one scene and then asserts it is actually playable.
        ///
        /// A build that throws no exception still proves very little: the builder wires
        /// dozens of references by hand, and a null one shows up as a black screen or a
        /// level that never starts rather than as an error. This checks the things that
        /// silently break, and fails the run when any of them is missing.
        /// </summary>
        public static void VerifyBuild()
        {
            Run(() =>
            {
                const string theme = "Industrial Warehouse";

                // Built twice on purpose. The first build creates the generated assets;
                // the second has to cope with every one of them already existing, which
                // is the path anyone takes the second time they use the menu. Only the
                // second result is inspected.
                FPSKitSceneBuilder.BuildScene(theme, askFirst: false);
                FPSKitSceneBuilder.BuildScene(theme, askFirst: false);

                var problems = new List<string>();

                CheckPlayer(problems);
                CheckLevels(problems);
                CheckHud(problems);
                CheckEquipment(problems);
                CheckIndustrialPerimeter(problems);

                if (UnityEngine.Object.FindAnyObjectByType<GameDirector>() == null)
                    problems.Add("no GameDirector: score, combo and pause would not work");

                if (!NavMesh.SamplePosition(Vector3.zero, out _, 25f, NavMesh.AllAreas))
                    problems.Add("NavMesh did not bake: nothing would be able to move");

                if (problems.Count > 0)
                    throw new Exception($"\"{theme}\" built but is not playable:\n  - " +
                                        string.Join("\n  - ", problems));

                Debug.Log($"[FPSKitBatch] verify passed: \"{theme}\" is wired and playable");
            });
        }

        private static void CheckIndustrialPerimeter(List<string> problems)
        {
            var boundary = GameObject.Find("Arena/Perimeter/Boundary");
            if (boundary == null)
            {
                problems.Add("no industrial perimeter boundary");
                return;
            }

            if (boundary.GetComponent<MeshCollider>() != null ||
                boundary.GetComponents<BoxCollider>().Length < 4)
                problems.Add("industrial perimeter must use four stable box colliders, not one oversized mesh collider");

            int beacons = 0;
            foreach (var spin in UnityEngine.Object.FindObjectsByType<MachineSpin>(FindObjectsSortMode.None))
                if (spin.gameObject.name.StartsWith("GateWarningRotor_")) beacons++;

            if (beacons != 4)
                problems.Add($"industrial perimeter has {beacons} of 4 rotating gate beacons");
        }

        private static void CheckPlayer(List<string> problems)
        {
            var player = GameObject.FindGameObjectWithTag("Player");
            if (player == null)
            {
                problems.Add("no Player-tagged object");
                return;
            }

            if (player.GetComponent<PlayerMotor>() == null) problems.Add("player has no PlayerMotor");
            if (player.GetComponent<CharacterController>() == null) problems.Add("player has no CharacterController");

            var health = player.GetComponent<Health>();
            if (health == null) problems.Add("player has no Health");
            else if (health.maxHealth <= 0f) problems.Add("player health pool is empty");

            if (player.GetComponentInChildren<Camera>() == null)
                problems.Add("player has no camera: the game view would stay black");

            var weapon = player.GetComponentInChildren<Weapon>();
            if (weapon == null) problems.Add("player has no Weapon");
            else if (weapon.data == null) problems.Add("weapon has no WeaponData: it could not fire");
        }

        /// <summary>
        /// The bomb, the belt and the loadout that decides what the player is carrying.
        ///
        /// Every reference here is optional at runtime and fails silently when it is not
        /// wired -- a bomb key that does nothing, a belt counter that never appears, a
        /// gun the store sold and the player never receives. Those are exactly the
        /// failures a build check exists for.
        /// </summary>
        private static void CheckEquipment(List<string> problems)
        {
            var player = GameObject.FindGameObjectWithTag("Player");
            if (player == null) return;

            var loadout = player.GetComponent<PlayerLoadout>();
            if (loadout == null)
            {
                problems.Add("player has no PlayerLoadout: nothing bought in the store would " +
                             "ever reach them");
                return;
            }

            if (loadout.catalog == null)
                problems.Add("PlayerLoadout has no StoreCatalog: the player would keep the " +
                             "builder's rifle whatever they bought");

            var bombs = player.GetComponent<BombThrower>();
            if (bombs == null) problems.Add("player has no BombThrower");
            else
            {
                if (bombs.indicator == null)
                    problems.Add("BombThrower has no aim indicator: bombs would be thrown blind");

                if (bombs.groundMask == 0)
                    problems.Add("BombThrower has an empty ground mask: the aim ray would " +
                                 "land on nothing and every throw would be refused");
            }

            if (player.GetComponent<ConsumableBelt>() == null)
                problems.Add("player has no ConsumableBelt: energy drinks could not be used");

            var melee = player.GetComponent<MeleeStrike>();
            if (melee == null)
                problems.Add("player has no MeleeStrike: the punch key would do nothing");
            else if (melee.supportHand == null || melee.weapon == null)
                problems.Add("MeleeStrike has no weapon or support hand: the rifle-butt strike would be invisible");

            var catalog = loadout.catalog;
            if (catalog == null) return;

            if (catalog.StarterGun == null)
                problems.Add("the store has no starter gun, so a new player would go in unarmed");

            foreach (var gun in catalog.guns)
            {
                if (gun == null) continue;

                if (gun.data == null) problems.Add($"store gun \"{gun.id}\" has no WeaponData");
                else if (gun.data.impacts == null)
                    problems.Add($"store gun \"{gun.id}\" has no impact library: it would hit silently");
            }

            foreach (var bomb in catalog.bombs)
            {
                if (bomb == null) continue;

                if (bomb.data == null) problems.Add($"store bomb \"{bomb.id}\" has no BombData");
                else if (bomb.data.bombPrefab == null)
                    problems.Add($"store bomb \"{bomb.id}\" has no prefab: it would go off in your hand");
                else if (bomb.data.explosionPrefab == null)
                    problems.Add($"store bomb \"{bomb.id}\" has no explosion prefab: it would " +
                                 "damage invisibly");
            }

            foreach (var item in catalog.consumables)
                if (item != null && item.data == null)
                    problems.Add($"store item \"{item.id}\" has no ConsumableData");
        }

        private static void CheckLevels(List<string> problems)
        {
            var manager = UnityEngine.Object.FindAnyObjectByType<LevelManager>();
            if (manager == null)
            {
                problems.Add("no LevelManager");
                return;
            }

            if (manager.player == null) problems.Add("LevelManager has no player reference");
            if (manager.baseEnemyPrefab == null) problems.Add("LevelManager has no base enemy prefab");

            // A missing level set is the one failure that still plays: the manager falls
            // back to a stand-in level, so the arena looks fine and offers exactly one
            // unnamed level that the dashboard knows nothing about.
            if (manager.levels == null)
                problems.Add("LevelManager has no LevelSet: the arena would fall back to one " +
                             "stand-in level and the dashboard would show no ladder");
            else if (manager.levels.Count == 0)
                problems.Add("the arena's LevelSet is empty: there is nothing to play");

            if (manager.enemyTypes == null || manager.enemyTypes.Length == 0)
            {
                problems.Add("LevelManager roster is empty: no enemy would ever spawn");
                return;
            }

            int usable = 0;
            int bosses = 0;

            foreach (var type in manager.enemyTypes)
            {
                if (type == null || type.archetype == null) continue;

                usable++;
                if (type.IsBoss) bosses++;
            }

            if (usable == 0) problems.Add("no roster entry has an archetype");

            bool wantsBoss = false;

            if (manager.levels != null)
                foreach (var level in manager.levels.levels)
                    if (level != null && level.hasBoss) wantsBoss = true;

            if (bosses == 0 && wantsBoss)
                problems.Add("a level asks for a boss but no archetype has the Boss role");

            if (manager.healthPickupPrefab == null) problems.Add("no health pickup prefab wired");
        }

        private static void CheckHud(List<string> problems)
        {
            var hud = UnityEngine.Object.FindAnyObjectByType<HUDController>();
            if (hud == null)
            {
                problems.Add("no HUDController");
                return;
            }

            if (hud.playerHealth == null) problems.Add("HUD is not bound to player health");
            if (hud.weapon == null) problems.Add("HUD is not bound to the weapon");
            if (hud.levelManager == null) problems.Add("HUD is not bound to the level manager");
            if (hud.healthFill == null) problems.Add("HUD has no health bar fill");
            if (hud.bossPanel == null) problems.Add("HUD has no boss bar");
            if (hud.pausePanel == null) problems.Add("HUD has no pause panel");

            if (hud.crosshairArms == null || hud.crosshairArms.Length < 4)
                problems.Add("HUD crosshair needs four arms");

            if (hud.bombPanel == null) problems.Add("HUD has no bomb counter");
            if (hud.beltPanel == null) problems.Add("HUD has no belt counter");
            if (hud.bombRangeText == null) problems.Add("HUD has no bomb range readout");
            if (hud.coinText == null) problems.Add("HUD has no coin counter");

            CheckResults(problems);

            // A filled Image silently ignores fillAmount with no sprite, so the bars
            // would render as full blocks that never move.
            if (hud.healthFill != null && hud.healthFill.sprite == null)
                problems.Add("health bar has no sprite: fillAmount would do nothing");
        }

        /// <summary>
        /// The results screen is the whole reward loop, and every one of its parts is an
        /// optional reference that fails silently when it is not wired: no stars, no
        /// Next Level, or -- worst -- no panel at all, which reads as the game hanging
        /// the moment a level ends.
        /// </summary>
        private static void CheckResults(List<string> problems)
        {
            var results = UnityEngine.Object.FindAnyObjectByType<LevelResultsUI>();
            if (results == null)
            {
                problems.Add("no LevelResultsUI: nothing would appear when a level ends");
                return;
            }

            if (results.panel == null) problems.Add("the results screen has no panel to show");
            if (results.levelManager == null) problems.Add("the results screen is not bound to the level manager");

            if (results.stars == null || results.stars.Length < 3)
                problems.Add("the results screen needs three stars");

            if (results.retryButton == null) problems.Add("the results screen has no replay button");
            if (results.nextButton == null) problems.Add("the results screen has no next-level button");
            if (results.dashboardButton == null) problems.Add("the results screen has no dashboard button");
            if (results.titleText == null) problems.Add("the results screen has no title");
        }

        // ==================================================================
        /// <summary>
        /// Builds a browser-playable WebGL player, so the game can be handed to someone
        /// as a link rather than as a repository.
        ///
        ///   Tools/unity-batch.sh FPSKitBatch.BuildWebGL -buildTarget WebGL
        ///
        /// Ships the dashboard and every arena. It used to ship one arena and nothing
        /// else, on the reasoning that the game never switched level -- which was true
        /// when Restart reloaded the scene it was already in and there was no level
        /// select. There is one now, so the other five are exactly what a player is
        /// being offered, and the dashboard has to be index 0 or the build opens
        /// straight into a fight.
        ///
        /// The scene list is passed explicitly rather than read from Build Settings,
        /// which still carries Unity's empty SampleScene template.
        /// </summary>
        public static void BuildWebGL()
        {
            Run(() =>
            {
                string output = ReadArg(OutputArg) ?? "Build/WebGL";

                string menu = FPSKitMenuBuilder.MenuScenePath;
                if (!File.Exists(menu))
                    throw new Exception($"{menu} is missing. Run BuildDashboard first.");

                bool fallback = !string.Equals(ReadArg(FallbackArg), "false",
                                                StringComparison.OrdinalIgnoreCase);
                ConfigureWebGL(fallback);

                // The dashboard first: index 0 is what the player boots into.
                var staged = new List<string>();
                var scenes = StageTouchScenes(menu, WebStagingTag, staged);
                var restoreTiers = WebShipsLowTierOnly();

                try
                {
                    // The dashboard loads arenas by name, and a staged copy is called
                    // something else -- so the catalog has to point at the staged names
                    // for the duration of the build.
                    RemapCatalogToStaged(staged, WebStagingTag);

                    var report = BuildPipeline.BuildPlayer(new BuildPlayerOptions
                    {
                        scenes = scenes.ToArray(),
                        locationPathName = output,
                        target = BuildTarget.WebGL,
                        targetGroup = BuildTargetGroup.WebGL,
                        options = BuildOptions.None,
                    });

                    var summary = report.summary;

                    if (summary.result != BuildResult.Succeeded)
                        throw new Exception($"WebGL build {summary.result} with " +
                                            $"{summary.totalErrors} error(s)");

                    WriteNetlifyHeaders(output);

                    Debug.Log($"[FPSKitBatch] WebGL build succeeded -> {output} " +
                              $"({scenes.Count} scenes, {summary.totalSize / 1048576f:0.0} MB payload, " +
                              $"{summary.totalTime.TotalMinutes:0.0} min)");
                }
                finally
                {
                    restoreTiers();
                    RestoreCatalog();

                    foreach (string copy in staged) AssetDatabase.DeleteAsset(copy);
                }
            });
        }

        /// <summary>
        /// Leaves the Medium and High quality tiers out of the browser build, for the length of the build; returns what puts them
        /// back. A browser always runs Low (QualityTiers.Current), but every tier in a build has its pipeline features' shader
        /// variants compiled: with High's probe volumes, SSAO and the rest, URP's Lit alone came to 4,536 variants for WebGL and
        /// the build was still compiling shaders after two and a half hours (2026-11-16). Desktop and Android builds keep all three.
        /// </summary>
        private static Action WebShipsLowTierOnly()
        {
            var found = AssetDatabase.LoadAllAssetsAtPath("ProjectSettings/QualitySettings.asset");
            var settings = found.Length > 0 ? found[0] : null;
            if (settings == null) return () => { };
            var excluded = new List<string>();
            var so = new SerializedObject(settings);
            var levels = so.FindProperty("m_QualitySettings");
            for (int i = 0; i < levels.arraySize; i++)
            {
                var level = levels.GetArrayElementAtIndex(i);
                string name = level.FindPropertyRelative("name").stringValue;
                if (string.Equals(name, "Low", StringComparison.OrdinalIgnoreCase)) continue;
                var platforms = level.FindPropertyRelative("excludedTargetPlatforms");
                bool already = false;
                for (int j = 0; j < platforms.arraySize; j++) already |= platforms.GetArrayElementAtIndex(j).stringValue == "WebGL";
                if (already) continue;
                platforms.arraySize++;
                platforms.GetArrayElementAtIndex(platforms.arraySize - 1).stringValue = "WebGL";
                excluded.Add(name);
            }
            so.ApplyModifiedPropertiesWithoutUndo();
            Debug.Log($"[FPSKitBatch] WebGL ships the Low tier only (left out: {string.Join(", ", excluded)})");
            return () =>
            {
                var back = new SerializedObject(settings);
                var all = back.FindProperty("m_QualitySettings");
                for (int i = 0; i < all.arraySize; i++)
                {
                    var level = all.GetArrayElementAtIndex(i);
                    if (!excluded.Contains(level.FindPropertyRelative("name").stringValue)) continue;
                    var platforms = level.FindPropertyRelative("excludedTargetPlatforms");
                    for (int j = platforms.arraySize - 1; j >= 0; j--)
                        if (platforms.GetArrayElementAtIndex(j).stringValue == "WebGL") platforms.DeleteArrayElementAtIndex(j);
                }
                back.ApplyModifiedPropertiesWithoutUndo();
            };
        }

        /// <summary>
        /// Copies every arena, drops the on-screen controls into the copy, and returns
        /// the scene list to build -- dashboard first, because index 0 is what the
        /// player boots into.
        ///
        /// <b>The touch layer goes into a throwaway copy rather than into the scene.</b>
        /// Saving it back would leave a generated scene carrying something the builder
        /// does not put there, which the next BuildScene would silently wipe -- a
        /// half-state worse than either end of it.
        ///
        /// Which is exactly why this has to be shared rather than copied per platform.
        /// A phone build without it is not a broken-looking game, it is a game with no
        /// controls at all: TouchControls turns MobileInput on because
        /// Application.isMobilePlatform is true, and then there is no joystick, no look
        /// area and no buttons in the scene for it to read. The player lands in an arena
        /// and cannot move, look or fire, and nothing anywhere says why.
        /// </summary>
        private static List<string> StageTouchScenes(string menuScene, string tag,
                                                     List<string> staged)
        {
            var scenes = new List<string> { menuScene };

            // -fpskitDistricts "Industrial Warehouse,Night Rooftop": only these (the first playable phone build, 2026-12-07,
            // packs one small district, never the whole world). Absent: every district, as before. Unknown names fail.
            var only = new List<string>();
            foreach (string part in (ReadArg(DistrictsArg) ?? "").Split(','))
            {
                string n = part.Trim();
                if (n.Length == 0) continue;
                if (Array.IndexOf(FPSKitThemes.Names, n) < 0)
                    throw new Exception($"{DistrictsArg}: no district named \"{n}\" (known: {string.Join(", ", FPSKitThemes.Names)})");
                only.Add(n);
            }

            foreach (string themeName in FPSKitThemes.Names)
            {
                if (only.Count > 0 && !only.Contains(themeName)) continue;
                string bare = themeName.Replace(" ", "");
                string source = $"Assets/FPSKit_Generated/Scenes/{bare}.unity";

                if (!File.Exists(source))
                {
                    Debug.LogWarning($"[FPSKitBatch] {source} is missing and is being left out " +
                                     "of the build. Run BuildAllThemes.");
                    continue;
                }

                string copy = $"Assets/FPSKit_Generated/Scenes/{tag}{bare}.unity";

                var scene = EditorSceneManager.OpenScene(source, OpenSceneMode.Single);
                FPSKitMobileControls.AddMobileControls(askFirst: false);
                // The desert town ships full on PC and reduced on phones and in the browser (his pick, 2026-10-20): the
                // staged copy is the one reduced, the real scene is untouched.
                var theme = FPSKitThemes.GetOrCreate(themeName);
                if (theme != null && theme.desertTownZone)
                {
                    var sb = new System.Text.StringBuilder();
                    FPSKitReducedCopy.ReduceScene(scene, sb);
                    Debug.Log($"[FPSKitBatch] {themeName} reduced for the touch build:\n{sb}");
                }
                EditorSceneManager.SaveScene(scene, copy, saveAsCopy: true);

                staged.Add(copy);
                scenes.Add(copy);
                // The town's rooms (RoomScenes loads them by name): shared, not staged.
                if (theme != null && theme.desertTownZone) scenes.AddRange(FPSKitTownRoomScenes.ExistingPaths());
            }

            if (scenes.Count < 2) throw new Exception("no arenas were available to build.");

            return scenes;
        }

        // ==================================================================
        /// <summary>
        /// Builds an Android App Bundle for Google Play, or an APK for a real device.
        ///
        ///   Tools/unity-batch.sh FPSKitBatch.BuildAndroid -buildTarget Android
        ///   ... -fpskitApk                     sideloadable APK instead of an AAB
        ///   ... -fpskitAppId com.you.game      overrides the application id
        ///   ... -fpskitVersion 1.1.0 -fpskitVersionCode 4
        ///   ... -fpskitDistricts "Industrial Warehouse"   only these districts (default: all)
        ///
        /// Ships the dashboard and every arena through <see cref="StageTouchScenes"/>,
        /// which is not optional on a phone: without it the game has no controls at all.
        ///
        /// Signing comes from the environment and never from the repository --
        /// FPSKIT_KEYSTORE, FPSKIT_KEYSTORE_PASS, FPSKIT_KEY_ALIAS, FPSKIT_KEY_PASS. With
        /// none of them set the output is debug-signed, which runs on a device and is
        /// rejected by Play; the build says so rather than letting that be discovered at
        /// upload time.
        /// </summary>
        public static void BuildAndroid()
        {
            Run(() =>
            {
                bool apk = HasFlag(ApkArg);
                string output = ReadArg(OutputArg) ??
                                $"Build/Android/{SafeFileName(PlayerSettings.productName)}" +
                                (apk ? ".apk" : ".aab");

                string menu = FPSKitMenuBuilder.MenuScenePath;
                if (!File.Exists(menu))
                    throw new Exception($"{menu} is missing. Run BuildDashboard first.");

                ConfigureAndroid(apk);

                Directory.CreateDirectory(Path.GetDirectoryName(Path.GetFullPath(output)));

                var staged = new List<string>();
                var scenes = StageTouchScenes(menu, AndroidStagingTag, staged);

                try
                {
                    RemapCatalogToStaged(staged, AndroidStagingTag);

                    var report = BuildPipeline.BuildPlayer(new BuildPlayerOptions
                    {
                        scenes = scenes.ToArray(),
                        locationPathName = output,
                        target = BuildTarget.Android,
                        targetGroup = BuildTargetGroup.Android,
                        options = BuildOptions.None,
                    });

                    var summary = report.summary;

                    if (summary.result != BuildResult.Succeeded)
                        throw new Exception($"Android build {summary.result} with " +
                                            $"{summary.totalErrors} error(s)");

                    Debug.Log($"[FPSKitBatch] Android build succeeded -> {output} " +
                              $"({scenes.Count} scenes, {summary.totalSize / 1048576f:0.0} MB, " +
                              $"{summary.totalTime.TotalMinutes:0.0} min)");
                }
                finally
                {
                    RestoreCatalog();

                    foreach (string copy in staged) AssetDatabase.DeleteAsset(copy);
                }
            });
        }

        /// <summary>
        /// Everything a Play upload depends on, set in code rather than left to whatever
        /// the last person to open the Inspector chose.
        /// </summary>
        private static void ConfigureAndroid(bool apk)
        {
            string id = ResolveApplicationId();

            PlayerSettings.SetApplicationIdentifier(NamedBuildTarget.Android, id);
            PlayerSettings.SetScriptingBackend(NamedBuildTarget.Android,
                                               ScriptingImplementation.IL2CPP);

            // Both architectures. ARM64 alone satisfies Play's 64-bit rule and is what
            // the project had, but it also refuses to install on a 32-bit-only phone --
            // which is exactly the hardware most likely to be somebody's only one.
            PlayerSettings.Android.targetArchitectures =
                AndroidArchitecture.ARMv7 | AndroidArchitecture.ARM64;

            PlayerSettings.Android.minSdkVersion = (AndroidSdkVersions)MinSdk;

            // Explicit, not Automatic. Automatic means "the highest SDK installed", and
            // a preview SDK is a thing an editor install can quietly acquire -- an app
            // targeting one is not publishable, and the setting that caused it reads as
            // the sensible choice.
            PlayerSettings.Android.targetSdkVersion = (AndroidSdkVersions)TargetSdk;

            // Not forced on: the app's INTERNET permission comes from its networking itself (single player is a loopback
            // host, co-op later), accepted 2026-12-07 (Docs/MULTIPLAYER.md "Network and privacy"). Offline play never
            // leaves the device; Tools/Cloud/remote/verify-apk.sh fails on any permission beyond the allowed list.
            PlayerSettings.Android.forceInternetPermission = false;
            PlayerSettings.Android.forceSDCardPermission = false;

            PlayerSettings.Android.androidIsGame = true;
            PlayerSettings.Android.splitApplicationBinary = false;
            EditorUserBuildSettings.buildAppBundle = !apk;

            FPSKitGraphics.ApplyOrientation();

            string version = ReadArg(VersionArg);
            if (!string.IsNullOrWhiteSpace(version)) PlayerSettings.bundleVersion = version;

            string code = ReadArg(VersionCodeArg);
            if (int.TryParse(code, out int parsed))
            {
                if (parsed <= 0) throw new Exception($"{VersionCodeArg} must be a positive integer.");
                PlayerSettings.Android.bundleVersionCode = parsed;
            }

            ConfigureSigning();

            Debug.Log($"[FPSKitBatch] Android: id \"{id}\", version " +
                      $"{PlayerSettings.bundleVersion} (code {PlayerSettings.Android.bundleVersionCode}), " +
                      $"minSdk {MinSdk}, targetSdk {TargetSdk}, IL2CPP, ARMv7+ARM64, " +
                      $"{(apk ? "APK" : "AAB")}, permissions checked after the build by verify-apk.sh");
        }

        /// <summary>Android 8.0. Below this the 64-bit and IL2CPP story stops being worth it.</summary>
        private const int MinSdk = 26;

        /// <summary>
        /// The API level the app declares it was written for. Play enforces a floor that
        /// rises every year, so this is a number to check against the Console before a
        /// release rather than one to set once and forget.
        /// </summary>
        private const int TargetSdk = 36;

        /// <summary>
        /// Application ids that must never reach Play, because they are somebody else's
        /// name or an obvious placeholder.
        /// </summary>
        private static readonly string[] ForbiddenIdFragments =
        {
            "unity.template", "unitytechnologies", "unity3d", "defaultcompany",
            "com.company", "com.example", "com.mycompany", "yourcompany", "changeme"
        };

        /// <summary>
        /// The application id to build with, refusing anything that would be a permanent
        /// mistake.
        ///
        /// <b>This is the one setting in the project that cannot be taken back.</b> An
        /// application id is the app's identity on Google Play: after the first upload it
        /// can never be changed, by anyone, and changing your mind means a new listing
        /// with no installs, no reviews and no history. The project shipped with Unity's
        /// URP template id -- com.UnityTechnologies.com.unity.template.urpblank -- which
        /// is both a placeholder and a claim to be Unity Technologies, and it would have
        /// been permanent the moment anybody pressed upload.
        ///
        /// So a build refuses rather than warns. A warning in a log is read after the
        /// upload.
        /// </summary>
        private static string ResolveApplicationId()
        {
            string id = ReadArg(AppIdArg);

            if (string.IsNullOrWhiteSpace(id))
                id = PlayerSettings.GetApplicationIdentifier(NamedBuildTarget.Android);

            if (string.IsNullOrWhiteSpace(id))
                throw new Exception($"No Android application id is set. Pass {AppIdArg} com.you.game");

            foreach (string bad in ForbiddenIdFragments)
                if (id.IndexOf(bad, StringComparison.OrdinalIgnoreCase) >= 0)
                    throw new Exception(
                        $"The Android application id is \"{id}\", which contains \"{bad}\" -- a " +
                        "placeholder or somebody else's name. An application id is permanent " +
                        "once the app is on Google Play and can never be changed afterwards, so " +
                        $"this build is refused. Set your own with {AppIdArg} com.yourdomain.game");

            // Play's own rule: two or more segments, each starting with a letter, and
            // nothing in them but letters, digits and underscores.
            if (!System.Text.RegularExpressions.Regex.IsMatch(
                    id, @"^[A-Za-z][A-Za-z0-9_]*(\.[A-Za-z][A-Za-z0-9_]*)+$"))
                throw new Exception(
                    $"\"{id}\" is not a valid Android application id. It needs at least two " +
                    "dot-separated segments, each starting with a letter and containing only " +
                    "letters, digits and underscores -- for example com.yourdomain.game");

            return id;
        }

        /// <summary>
        /// Signing, taken from the environment and never from the repository.
        ///
        /// A keystore committed to a public repository is a signing key published to the
        /// world, and the upload key is the only thing that proves an update to Play came
        /// from you. The .gitignore refuses the file types; this refuses to want them
        /// anywhere near the project in the first place.
        ///
        /// An unsigned build is not failed, because it is exactly what you want for a
        /// device test -- but it is stated plainly, because a debug-signed bundle is
        /// rejected at upload and the message Play gives for it is not obvious.
        /// </summary>
        private static void ConfigureSigning()
        {
            string store = Environment.GetEnvironmentVariable("FPSKIT_KEYSTORE");
            string storePass = Environment.GetEnvironmentVariable("FPSKIT_KEYSTORE_PASS");
            string alias = Environment.GetEnvironmentVariable("FPSKIT_KEY_ALIAS");
            string aliasPass = Environment.GetEnvironmentVariable("FPSKIT_KEY_PASS");

            bool complete = !string.IsNullOrEmpty(store) && !string.IsNullOrEmpty(storePass) &&
                            !string.IsNullOrEmpty(alias) && !string.IsNullOrEmpty(aliasPass);

            if (!complete)
            {
                PlayerSettings.Android.useCustomKeystore = false;

                Debug.LogWarning(
                    "[FPSKitBatch] No signing key in the environment, so this build is " +
                    "debug-signed. It installs on a device and Google Play will reject it. " +
                    "Set FPSKIT_KEYSTORE, FPSKIT_KEYSTORE_PASS, FPSKIT_KEY_ALIAS and " +
                    "FPSKIT_KEY_PASS to sign it for upload.");

                return;
            }

            if (!File.Exists(store))
                throw new Exception($"FPSKIT_KEYSTORE points at \"{store}\", which does not exist.");

            PlayerSettings.Android.useCustomKeystore = true;
            PlayerSettings.Android.keystoreName = store;
            PlayerSettings.Android.keystorePass = storePass;
            PlayerSettings.Android.keyaliasName = alias;
            PlayerSettings.Android.keyaliasPass = aliasPass;

            // The path only. Never the passwords, and never the alias -- a log is a file
            // that gets pasted into issues.
            Debug.Log($"[FPSKitBatch] Signing with the keystore at {store}");
        }

        private static string SafeFileName(string value)
        {
            foreach (char bad in Path.GetInvalidFileNameChars()) value = value.Replace(bad, '_');
            return value.Replace(" ", "");
        }

        /// <summary>Scene name each catalog entry had before the build renamed it.</summary>
        private static readonly Dictionary<string, string> OriginalSceneNames =
            new Dictionary<string, string>();

        /// <summary>
        /// Points the arena catalog at the staged scene copies.
        ///
        /// The dashboard loads an arena by scene name, and the copies carrying the touch
        /// layer are named differently -- so without this every card in the shipped build
        /// would report the arena as missing from Build Settings and refuse to start.
        /// Undone in RestoreCatalog, which the build's finally block always reaches.
        /// </summary>
        private static void RemapCatalogToStaged(List<string> staged, string tag)
        {
            var catalog = AssetDatabase.LoadAssetAtPath<ArenaCatalog>(FPSKitMenuBuilder.CatalogPath);
            if (catalog == null) return;

            OriginalSceneNames.Clear();

            foreach (string path in staged)
            {
                string stagedName = Path.GetFileNameWithoutExtension(path);
                string realName = stagedName.Replace(tag, "");

                var entry = catalog.Find(realName);
                if (entry == null) continue;

                OriginalSceneNames[stagedName] = entry.sceneName;
                entry.sceneName = stagedName;
            }

            EditorUtility.SetDirty(catalog);
            AssetDatabase.SaveAssets();
        }

        private static void RestoreCatalog()
        {
            if (OriginalSceneNames.Count == 0) return;

            var catalog = AssetDatabase.LoadAssetAtPath<ArenaCatalog>(FPSKitMenuBuilder.CatalogPath);

            if (catalog != null)
            {
                foreach (var pair in OriginalSceneNames)
                {
                    var entry = catalog.Find(pair.Key);
                    if (entry != null) entry.sceneName = pair.Value;
                }

                EditorUtility.SetDirty(catalog);
                AssetDatabase.SaveAssets();
            }

            OriginalSceneNames.Clear();
        }

        /// <summary>
        /// The WebGL settings a shared link actually depends on.
        ///
        /// Decompression Fallback is the one that decides whether the page works at all.
        /// Unity compresses the build with Brotli and expects the server to answer with
        /// Content-Encoding: br. A static host that does not -- GitHub Pages never does,
        /// and itch.io only for uploads it recognises -- hands the browser a blob it
        /// cannot read, and the loading bar simply never finishes, with nothing in the
        /// console naming the cause. The fallback ships a decompressor inside the build
        /// so it stops depending on a header nobody controls.
        ///
        /// Exception support goes down to explicitly thrown only: full support costs size
        /// and speed to produce stack traces for a build nobody is going to debug.
        /// </summary>
        private static void ConfigureWebGL(bool decompressionFallback)
        {
            // Handheld players only -- WebGL ignores it -- but it costs nothing here and
            // means an Android build of the same project is landscape without a second
            // place to remember.
            FPSKitGraphics.ApplyOrientation();

            PlayerSettings.WebGL.compressionFormat = WebGLCompressionFormat.Brotli;
            PlayerSettings.WebGL.decompressionFallback = decompressionFallback;
            PlayerSettings.WebGL.exceptionSupport = WebGLExceptionSupport.ExplicitlyThrownExceptionsOnly;

            // A returning visitor gets the payload from the browser cache instead of
            // downloading it again.
            PlayerSettings.WebGL.dataCaching = true;

            // Unity's stock page is a 960x600 canvas in the corner of a white document,
            // titled "Unity Web Player", with no hint of what any key does and an
            // alert() for a loading failure. Ours is in Assets/WebGLTemplates/FPSKit.
            // Named with the PROJECT: prefix, which is how Unity tells a template in the
            // project from one shipped with the editor.
            PlayerSettings.WebGL.template = "PROJECT:" + WebTemplateName;

            string templateDir = $"Assets/WebGLTemplates/{WebTemplateName}";
            if (!Directory.Exists(templateDir))
                throw new Exception($"{templateDir} is missing -- the build would " +
                                    "silently fall back to Unity's stock page.");

            Debug.Log($"[FPSKitBatch] WebGL: Brotli, decompression fallback " +
                      $"{(decompressionFallback ? "ON (works on any static host)" : "OFF (host must send Content-Encoding: br)")}, " +
                      "explicit-only exceptions, data caching on");
        }

        /// <summary>
        /// Drops a Netlify/Cloudflare "_headers" file beside the build.
        ///
        /// Unity writes the payload already Brotli-compressed but cannot make the server
        /// admit it. Without Content-Encoding the browser saves the compressed bytes
        /// verbatim and the loading bar never finishes -- and because it is a header
        /// problem rather than a code one, nothing appears in the console to say so. The
        /// Content-Type lines matter too: a .wasm.br served as anything but
        /// application/wasm loses the browser's streaming compiler.
        ///
        /// Harmless on a host that ignores it, and on a build that kept the fallback --
        /// those files are named .unityweb and match none of these rules.
        /// </summary>
        private static void WriteNetlifyHeaders(string output)
        {
            const string headers =
                "# Unity WebGL ships pre-compressed; these tell the host to say so.\n" +
                "/Build/*.wasm.br\n" +
                "  Content-Encoding: br\n" +
                "  Content-Type: application/wasm\n" +
                "/Build/*.js.br\n" +
                "  Content-Encoding: br\n" +
                "  Content-Type: application/javascript\n" +
                "/Build/*.data.br\n" +
                "  Content-Encoding: br\n" +
                "  Content-Type: application/octet-stream\n" +
                "/Build/*.symbols.json.br\n" +
                "  Content-Encoding: br\n" +
                "  Content-Type: application/json\n";

            File.WriteAllText(Path.Combine(output, "_headers"), headers);
            Debug.Log("[FPSKitBatch] wrote _headers for Netlify / Cloudflare Pages");
        }

        // ==================================================================
        private static void Run(Action work)
        {
            try
            {
                work();
                AssetDatabase.SaveAssets();
                EditorApplication.Exit(0);
            }
            catch (Exception e)
            {
                // Log before exiting -- an unflushed exception reads as a hang.
                Debug.LogError($"[FPSKitBatch] FAILED: {e}");
                EditorApplication.Exit(1);
            }
        }

        /// <summary>
        /// Whether a valueless switch was passed. ReadArg cannot answer this: it returns
        /// the *next* argument, so a trailing flag reads as absent and a flag followed by
        /// another flag reads as that flag's name.
        /// </summary>
        private static bool HasFlag(string flag)
            => Array.IndexOf(Environment.GetCommandLineArgs(), flag) >= 0;

        private static string ReadArg(string flag)
        {
            var args = Environment.GetCommandLineArgs();

            for (int i = 0; i < args.Length - 1; i++)
                if (args[i] == flag) return args[i + 1];

            return null;
        }
    }
}
#endif
