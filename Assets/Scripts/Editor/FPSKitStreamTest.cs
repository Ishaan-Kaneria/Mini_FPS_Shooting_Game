#if UNITY_EDITOR
using System;
using System.Collections;
using System.Collections.Generic;
using System.IO;
using System.Linq;
using System.Text;
using UnityEditor;
using UnityEditor.SceneManagement;
using UnityEngine;
using UnityEngine.AI;
using UnityEngine.Profiling;
using UnityEngine.SceneManagement;

namespace FPSKit.EditorTools
{
    /// <summary>
    /// The phase 2b streaming prototype, walked (FPSKitBatch.VerifyDesertStream), and the same walk on the whole
    /// desert for comparison (FPSKitBatch.MeasureDesertBaseline). Run each in its own process so their memory does
    /// not mix. Reports: Build/StreamTest/stream.txt and baseline.txt.
    ///
    /// The walk: every shared edge of the 2 x 2 patch crossed both ways, and both diagonals through the four-tile
    /// corner both ways, at a sprint (8 m/s) along the navmesh, with the game clock fixed at 1/60 s a frame so both
    /// runs move identically. Then (prototype only) a save in one tile and a reload, and a return trip across an edge
    /// with the origin shift brought down to 150 m so it fires, ending in another save and reload.
    ///
    /// Checked every frame of every crossing (prototype): ground under the player (a down ray meets a collider),
    /// never falling, at most one copy of each tile loaded, every enemy kept in the base scene, carried cash, wallet,
    /// kills and pickups unchanged by a crossing, and each tile arriving with the same colliders every time it loads.
    /// The shared edges' two terrains are sampled against each other whenever both are loaded, after shifts too.
    ///
    /// Measured on both: the longest frame (real time, the batch editor with no rendering, so CPU only) and peak
    /// memory (the process's resident set and Unity's own allocation) during the crossings.
    ///
    /// His real save and wallet are borrowed and put back (as VerifyWorldFlow does).
    /// </summary>
    public static class FPSKitStreamTest
    {
        const string BaselineScene = "Assets/FPSKit_Generated/Scenes/DesertOutpost.unity";
        const string ReportDir = "Build/StreamTest";
        const float Sprint = 8f;
        const double HardTimeout = 4200.0;

        static IEnumerator _run;
        static bool _prototype, _integrated;
        static int _autosaves, _rayOnlyMisses;
        static DateTime _saveStamp;
        static double _startedAt;
        static readonly List<string> Errors = new List<string>();
        static readonly List<string> Notes = new List<string>();
        static readonly StringBuilder Log = new StringBuilder();

        // borrowed
        static string _savedWorld;
        static bool _hadWorld, _borrowed;
        static int _coins, _earned;
        static float _capture;

        // ------------------------------------------------------------------ entry points
        public static void VerifyStream() => Start(prototype: true, integrated: false);
        /// <summary>The same walk with the world running as played: population on, autosave every 20 s (each checked).</summary>
        public static void VerifyStreamIntegrated() => Start(prototype: true, integrated: true);
        public static void MeasureBaseline() => Start(prototype: false, integrated: false);

        static void Start(bool prototype, bool integrated)
        {
            try
            {
                _prototype = prototype;
                _integrated = integrated;
                _autosaves = 0;
                _rayOnlyMisses = 0;
                _loads.Clear();
                _loadSeconds.Clear();
                _tileColliders.Clear();
                _tilePickups.Clear();
                string scene = prototype ? FPSKitStreamSlice.BasePath : BaselineScene;
                if (!File.Exists(scene)) throw new Exception($"{scene} does not exist{(prototype ? ": run FPSKitBatch.BuildDesertStreamPatch first" : "")}");
                Errors.Clear();
                Notes.Clear();
                Log.Clear();
                // The streamer loads tiles by name, so they must be in Build Settings for this run (FPSKitSceneRegistry;
                // removed again in Detach). Register checks the patch first and fails in seconds if anything is missing or
                // stale. Before 2026-12-07 a missing registration only showed as "ground not ready in 30 s".
                if (prototype) FPSKitSceneRegistry.Register();
                EditorSceneManager.OpenScene(scene, OpenSceneMode.Single);
                Borrow();
                SaveMigration.Apply();
                FPSKitPlayMode.SuspendStartScene();
                _run = prototype ? Prototype() : Baseline();
                _startedAt = EditorApplication.timeSinceStartup;
                EditorApplication.update += Tick;
                Debug.Log($"[FPSKitBatch] desert stream {(prototype ? "prototype walk" : "baseline walk")} started");
            }
            catch (Exception e)
            {
                Detach();
                Debug.LogError($"[FPSKitBatch] FAILED: {e}");
                EditorApplication.Exit(1);
            }
        }

        static void Tick()
        {
            try
            {
                if (EditorApplication.timeSinceStartup - _startedAt > HardTimeout) throw new Exception($"exceeded {HardTimeout}s");
                if (!_run.MoveNext()) Finish();
            }
            catch (Exception e)
            {
                Errors.Add($"stopped: {e.Message}");
                Debug.LogException(e);
                Finish();
            }
        }

        // ================================================================== routes (true coordinates)

        class Crossing
        {
            public string name;
            public Vector3 from, to;
            public bool corner;
        }

        static List<Crossing> Routes(Vector2 m)
        {
            float s = FPSKitStreamSlice.TileSize;
            Vector3 P(float x, float z) => new Vector3(m.x + x, 0f, m.y + z);
            var list = new List<Crossing>();
            void Both(string name, Vector3 a, Vector3 b, bool corner = false)
            {
                list.Add(new Crossing { name = name + " ->", from = a, to = b, corner = corner });
                list.Add(new Crossing { name = name + " <-", from = b, to = a, corner = corner });
            }
            Both("T00|T10", P(s - 100, s * 0.5f), P(s + 100, s * 0.5f));
            Both("T01|T11", P(s - 100, s * 1.5f), P(s + 100, s * 1.5f));
            Both("T00|T01", P(s * 0.5f, s - 100), P(s * 0.5f, s + 100));
            Both("T10|T11", P(s * 1.5f, s - 100), P(s * 1.5f, s + 100));
            Both("corner T00/T11", P(s - 90, s - 90), P(s + 90, s + 90), corner: true);
            Both("corner T10/T01", P(s + 90, s - 90), P(s - 90, s + 90), corner: true);
            return list;
        }

        static Vector2 PatchMin()
        {
            var st = WorldStreamer.Instance;
            if (st == null || st.tiles.Length == 0) return new Vector2(-256f, -256f);
            return new Vector2(st.tiles.Min(t => t.min.x), st.tiles.Min(t => t.min.y));
        }

        // ================================================================== the runs

        static IEnumerator Enter(string scenePath, string district)
        {
            while (!EditorApplication.isPlaying) { EditorApplication.EnterPlaymode(); yield return null; }
            _capture = Time.captureDeltaTime;
            Time.captureDeltaTime = 1f / 60f;
            WorldSave.Delete();
            WorldSession.Enter(district, "Stream test");
            EditorSceneManager.LoadSceneInPlayMode(scenePath, new LoadSceneParameters(LoadSceneMode.Single));
            for (int i = 0; i < 30; i++) yield return null;
            foreach (var x in Ready(30.0)) yield return x;

            // He cannot be killed in this walk, and nobody is shot: only streaming moves anything.
            var h = PlayerHealth();
            h.maxHealth = 1e7f;
            h.ResetHealth();
            if (_integrated) Integrate(); else Quiet();
        }

        /// <summary>The integrated run: the population stays on and the world autosaves every 20 s, so saves land mid-crossing.</summary>
        static void Integrate()
        {
            var wd = WorldDirector.Instance;
            if (wd == null) return;
            wd.autosaveInterval = 20f;
            typeof(WorldDirector).GetField("_nextAutosave", System.Reflection.BindingFlags.NonPublic | System.Reflection.BindingFlags.Instance)
                ?.SetValue(wd, Time.time + 20f);
            _saveStamp = File.Exists(WorldSave.FilePath) ? File.GetLastWriteTimeUtc(WorldSave.FilePath) : DateTime.MinValue;
        }

        /// <summary>An autosave just written: its position must be the player's true position (within a second of sprinting).</summary>
        static void CheckAutosave(string where)
        {
            if (!_integrated || !File.Exists(WorldSave.FilePath)) return;
            var stamp = File.GetLastWriteTimeUtc(WorldSave.FilePath);
            if (stamp == _saveStamp) return;
            _saveStamp = stamp;
            _autosaves++;
            var saved = WorldSave.Load();
            if (saved == null) { Errors.Add($"{where}: an autosave could not be read back"); return; }
            var at = WorldStreamer.ToTrue(Motor().transform.position);
            float off = new Vector2(saved.position.x - at.x, saved.position.z - at.z).magnitude;
            if (off > 10f) Errors.Add($"{where}: an autosave stored {Fmt(saved.position)} while the player stood at true {Fmt(at)} ({off:0.0} m)");
        }

        /// <summary>
        /// Only streaming may move anything during a walk: the world's population is stopped and cleared (an enemy run down
        /// by traffic in the first run counted a kill and a reward that had nothing to do with tiles) and the autosave,
        /// which banks carried coins, is put off. Duplicated rewards are still caught by the pickup count and the tile checks.
        /// </summary>
        static void Quiet()
        {
            var level = UnityEngine.Object.FindAnyObjectByType<LevelManager>();
            if (level != null)
            {
                level.ClearForRespawn();
                level.StopAllCoroutines();
                level.enabled = false;
            }
            var wd = WorldDirector.Instance;
            if (wd != null)
            {
                wd.autosaveInterval = 1e9f;
                typeof(WorldDirector).GetField("_nextAutosave", System.Reflection.BindingFlags.NonPublic | System.Reflection.BindingFlags.Instance)
                    ?.SetValue(wd, float.MaxValue);
            }
        }

        static IEnumerator Baseline()
        {
            foreach (var x in Iter(Enter(BaselineScene, "DesertOutpost"))) yield return x;
            Log.AppendLine("BASELINE: the whole Desert Outpost (one scene, its six room scenes), the same routes");
            var stats = new Stats();
            foreach (var c in Routes(new Vector2(-256f, -256f)))
                foreach (var x in Walk(c, stats, checks: false)) yield return x;
            stats.Write(Log, "all crossings");
            Log.AppendLine($"  process peak resident set over the whole run (VmHWM, includes loading): {Hwm() / 1048576f:0} MB");
        }

        static IEnumerator Prototype()
        {
            foreach (var x in Iter(Enter(FPSKitStreamSlice.BasePath, FPSKitStreamSlice.BaseName))) yield return x;
            var streamer = WorldStreamer.Instance ?? throw new Exception("the base has no WorldStreamer");
            var patch = PatchMin();
            Log.AppendLine($"PROTOTYPE: base + 2 x 2 tiles of {FPSKitStreamSlice.TileSize} m from ({patch.x}, {patch.y}); load within {streamer.loadRadius} m, unload past {streamer.unloadRadius} m");
            streamer.TileChanged += OnTile;

            var stats = new Stats();
            var routes = Routes(patch);
            for (int i = 0; i < routes.Count; i++)
            {
                foreach (var x in Walk(routes[i], stats, checks: true)) yield return x;

                // ---- a save in the tile just entered, and a reload, after the first crossing
                if (i == 0) foreach (var x in SaveAndReload("after crossing T00|T10")) yield return x;
            }
            stats.Write(Log, "all crossings");
            Log.AppendLine($"  process peak resident set over the whole run (VmHWM, includes loading): {Hwm() / 1048576f:0} MB");

            // ---- the return trip after an origin shift
            foreach (var x in ReturnTrip(patch)) yield return x;
            Log.AppendLine($"  tile loads seen: {string.Join(", ", _loads.Select(k => $"{k.Key} x{k.Value}"))}");
            foreach (var tileTimes in _loadSeconds.OrderBy(e => e.Key))
            {
                var secs = tileTimes.Value.OrderBy(x => x).ToList();
                _tileColliders.TryGetValue(tileTimes.Key, out int tileCols);
                _tilePickups.TryGetValue(tileTimes.Key, out int tilePicks);
                Log.AppendLine($"    {tileTimes.Key}: {secs.Count} loads, ask-to-active {secs[0]:0.00} / {secs[secs.Count / 2]:0.00} / {secs[secs.Count - 1]:0.00} s (min / median / max); " +
                               $"{tileCols} colliders and {tilePicks} pickups on every arrival");
            }
        }

        // ================================================================== one crossing

        class Stats
        {
            public double longest;
            public string longestWhere = "";
            public long peakRss, peakAlloc;
            public int frames;

            public void Write(StringBuilder log, string label)
            {
                log.AppendLine($"  {label}: longest frame {longest * 1000:0.0} ms ({longestWhere}), peak resident {peakRss / 1048576f:0} MB, " +
                               $"peak Unity allocation {peakAlloc / 1048576f:0} MB, {frames} frames");
            }
        }

        static IEnumerable<object> Walk(Crossing c, Stats total, bool checks)
        {
            var motor = Motor();
            var streamer = WorldStreamer.Instance;

            // Start: on the navmesh near the route's end points, with a complete path that crosses where it should.
            if (!FindPath(c, out var corners, out float nearCorner))
            {
                Errors.Add($"{c.name}: no complete navmesh path between its ends (tried offsets up to 60 m)");
                yield break;
            }
            motor.Teleport(corners[0] + Vector3.up * 0.05f, motor.transform.eulerAngles.y);
            if (streamer != null) streamer.HoldHere();
            foreach (var x in Ready(30.0)) yield return x;
            for (int i = 0; i < 30; i++) yield return null;      // the tiles around the start settle

            var director = GameDirector.Instance;
            var level = UnityEngine.Object.FindAnyObjectByType<LevelManager>();
            int carried = director != null ? director.CoinsEarned : 0, wallet = Wallet.Balance, kills = level != null ? level.Killed : 0;
            int pickups = Pickups();

            var stats = new Stats();
            double last = Time.realtimeSinceStartupAsDouble;
            int corner = 1, noGround = 0, frames = 0, fallen = 0, nudges = 0;
            Vector3 lastProgressAt = motor.transform.position;
            double lastProgressTime = Time.realtimeSinceStartupAsDouble;
            float worstEdge = 0f;
            string firstNoGround = null;

            while (corner < corners.Length)
            {
                yield return null;
                double now = Time.realtimeSinceStartupAsDouble;
                double frame = now - last;
                last = now;
                frames++;
                if (frames > 2 && frame > stats.longest) { stats.longest = frame; stats.longestWhere = $"{c.name}, {Describe()}"; }
                long alloc = Profiler.GetTotalAllocatedMemoryLong();
                if (alloc > stats.peakAlloc) stats.peakAlloc = alloc;
                if ((frames & 7) == 0) stats.peakRss = Math.Max(stats.peakRss, Rss());

                var target = WorldStreamer.ToLocal(corners[corner]);
                var pos = motor.transform.position;
                var flat = new Vector3(target.x - pos.x, 0f, target.z - pos.z);
                if (flat.magnitude < 0.6f) { corner++; continue; }
                if (streamer == null || !streamer.Holding)
                {
                    var cc = motor.GetComponent<CharacterController>();
                    cc.Move(flat.normalized * Mathf.Min(Sprint * Time.deltaTime, flat.magnitude));
                }

                if ((pos - lastProgressAt).magnitude > 0.5f) { lastProgressAt = pos; lastProgressTime = now; }
                else if (now - lastProgressTime > 6.0)
                {
                    // Stuck on the town's own geometry (a kerb the navmesh steps but the controller does not): not a streaming
                    // fault. Step to the next path corner and go on, so the rest of the crossing is still measured.
                    if (++nudges > 3) { Errors.Add($"{c.name}: blocked {nudges} times, last at {Describe()}"); break; }
                    Notes.Add($"{c.name}: stuck at {Describe()}, stepped to the next path corner");
                    motor.Teleport(WorldStreamer.ToLocal(corners[corner]) + Vector3.up * 0.05f, motor.transform.eulerAngles.y);
                    lastProgressAt = motor.transform.position; lastProgressTime = now;
                    continue;
                }

                if (!checks) continue;
                if (_integrated) { PlayerHealth().Heal(1e6f); CheckAutosave(c.name); }

                // Ground under him, unless he is being held for a tile.
                if (streamer == null || !streamer.Holding)
                {
                    bool sphere = GroundUnder(pos);
                    if (!sphere) { noGround++; firstNoGround ??= Describe() + " | " + NearbyColliders(pos); }
                    else if (!RayUnder(pos))
                    {
                        // The first run's single centre ray: what the sphere stands on that the ray misses.
                        if (_rayOnlyMisses++ < 5) Notes.Add($"{c.name}: centre ray finds nothing at {Describe()}, the controller-wide sphere does: {SphereHitDetail(pos)}");
                    }
                    if (pos.y < Mathf.Min(corners.Min(k => WorldStreamer.ToLocal(k).y)) - 4f) fallen++;
                }

                // One copy of each tile, enemies in the base.
                foreach (var dup in DuplicateTiles()) Errors.Add($"{c.name}: {dup} loaded twice at {Describe()}");
                foreach (var e in UnityEngine.Object.FindObjectsByType<EnemyAI>(FindObjectsSortMode.None))
                    if (e.gameObject.scene.name != FPSKitStreamSlice.BaseName && e.gameObject.scene.name != "DontDestroyOnLoad")
                    { Errors.Add($"{c.name}: an enemy lives in {e.gameObject.scene.name}: it would vanish with the tile"); break; }

                if ((frames % 30) == 0) worstEdge = Mathf.Max(worstEdge, EdgeGapNow());
            }

            total.longest = Math.Max(total.longest, stats.longest);
            if (stats.longest >= total.longest) total.longestWhere = stats.longestWhere;
            total.peakRss = Math.Max(total.peakRss, stats.peakRss);
            total.peakAlloc = Math.Max(total.peakAlloc, stats.peakAlloc);
            total.frames += frames;

            string extra = c.corner ? $", passes {nearCorner:0} m from the corner" : "";
            Log.AppendLine($"  {c.name}{extra}: longest frame {stats.longest * 1000:0.0} ms, peak resident {stats.peakRss / 1048576f:0} MB, " +
                           $"peak Unity {stats.peakAlloc / 1048576f:0} MB" +
                           (checks ? $"; no-ground frames {noGround}{(firstNoGround != null ? $" (first at {firstNoGround})" : "")}, falls {fallen}, worst edge gap {worstEdge * 100f:0.00} cm" : ""));

            if (!checks) yield break;
            if (noGround > 0) Errors.Add($"{c.name}: {noGround} frames with no collider under the player, first at {firstNoGround}");
            if (fallen > 0) Errors.Add($"{c.name}: the player fell ({fallen} frames below the route)");
            if (worstEdge > 0.01f) Errors.Add($"{c.name}: tiles' terrains differ by {worstEdge * 100f:0.0} cm at a shared edge");
            int nowCarried = director != null ? director.CoinsEarned : 0;
            int nowKills = level != null ? level.Killed : 0;
            if (_integrated)
            {
                // The world runs: kills and rewards may come, autosaves bank carried coins. Money is never lost (he cannot die
                // here) and never appears without a kill or a pickup taken.
                int before = carried + wallet, after = nowCarried + Wallet.Balance;
                if (after < before) Errors.Add($"{c.name}: money went down in a crossing ({before}->{after}, carried + wallet)");
                if (after > before && nowKills == kills && Pickups() >= pickups) Errors.Add($"{c.name}: money appeared with no kill or pickup ({before}->{after})");
                if (after != before || nowKills != kills) Notes.Add($"{c.name}: the world ran: kills {kills}->{nowKills}, carried + wallet {before}->{after}");
            }
            else
            {
                if (nowCarried != carried || Wallet.Balance != wallet) Errors.Add($"{c.name}: money changed in a crossing (carried {carried}->{nowCarried}, wallet {wallet}->{Wallet.Balance})");
                if (level != null && nowKills != kills) Errors.Add($"{c.name}: kills changed in a crossing ({kills}->{nowKills})");
                int nowPickups = Pickups();
                if (nowPickups != pickups) Errors.Add($"{c.name}: pickups in the world went {pickups}->{nowPickups} (a reward duplicated or lost by streaming)");
            }
        }

        // ================================================================== save, reload, origin shift

        static IEnumerable<object> SaveAndReload(string label)
        {
            var wd = WorldDirector.Instance ?? throw new Exception("no WorldDirector");
            wd.SaveNow(bank: true);
            var saved = WorldSave.Load();
            // Unloading destroys the streamer and the director in an order Unity does not define; the director's last save
            // comes from its OnDestroy. Once the origin has moved, force the worst order on purpose (streamer first): the
            // save must still be in true coordinates (2026-12-07: it was local, and the reload came back 219.59 m away).
            var streamerNow = WorldStreamer.Instance;
            if (streamerNow != null && streamerNow.Origin.sqrMagnitude > 1f)
            {
                var originNow = streamerNow.Origin;
                UnityEngine.Object.Destroy(streamerNow);
                yield return null;
                wd.SaveNow(bank: false);
                var savedAfter = WorldSave.Load().position;
                if (Vector3.Distance(savedAfter, saved.position) > 0.01f)
                    Errors.Add($"save {label} with the streamer destroyed first: saved {Fmt(savedAfter)} instead of {Fmt(saved.position)} (origin {Fmt(originNow)})");
                Log.AppendLine($"  save {label} with the streamer destroyed first (origin {Fmt(originNow)}): {Fmt(savedAfter)}, " +
                               $"{Vector3.Distance(savedAfter, saved.position):0.00} m from the true spot");
            }
            int wallet = Wallet.Balance;
            double t0 = Time.realtimeSinceStartupAsDouble;
            // The ground wait, taken apart: when the base scene arrives, when each tile arrives, when the hold lets go.
            var timeline = new List<string>();
            UnityEngine.Events.UnityAction<Scene, LoadSceneMode> onLoad = (sc, m) =>
                timeline.Add($"{sc.name} in at {Time.realtimeSinceStartupAsDouble - t0:0.00} s" +
                             (WorldStreamer.Instance != null && sc.name.StartsWith("DesertStream_T") ? $" ({WorldStreamer.Instance.LastLoadSeconds:0.00} s from asking)" : ""));
            SceneManager.sceneLoaded += onLoad;
            EditorSceneManager.LoadSceneInPlayMode(FPSKitStreamSlice.BasePath, new LoadSceneParameters(LoadSceneMode.Single));
            for (int i = 0; i < 10; i++) yield return null;
            try { foreach (var x in Ready(30.0)) yield return x; }
            finally { SceneManager.sceneLoaded -= onLoad; }
            double ready = Time.realtimeSinceStartupAsDouble - t0;
            timeline.Add($"hold released at {ready:0.00} s");
            Log.AppendLine($"  ground wait after reload {label}: {string.Join("; ", timeline)}");
            if (_integrated) Integrate(); else Quiet();
            for (int i = 0; i < 120; i++) yield return null;   // two seconds standing: a fall would show

            WorldStreamer.Instance.TileChanged += OnTile;
            var pos = WorldStreamer.ToTrue(Motor().transform.position);
            float off = Vector3.Distance(new Vector3(pos.x, 0f, pos.z), new Vector3(saved.position.x, 0f, saved.position.z));
            float drop = saved.position.y - pos.y;
            if (off > 0.6f) Errors.Add($"reload {label}: placed {off:0.00} m from the saved spot");
            if (drop > 1f) Errors.Add($"reload {label}: the player fell {drop:0.0} m after the reload");
            if (!GroundUnder(Motor().transform.position)) Errors.Add($"reload {label}: no ground under the player after the reload");
            foreach (var dup in DuplicateTiles()) Errors.Add($"reload {label}: {dup} loaded twice");
            if (Wallet.Balance != wallet) Errors.Add($"reload {label}: wallet {wallet}->{Wallet.Balance}");
            var h = PlayerHealth(); h.maxHealth = 1e7f; h.ResetHealth();
            Log.AppendLine($"  save + reload {label}: saved at {Fmt(saved.position)}, back at {Fmt(pos)} ({off:0.00} m), ground ready in {ready:0.0} s, " +
                           $"tiles loaded {string.Join(" ", WorldStreamer.Instance.LoadedTiles.OrderBy(n => n))}");
        }

        static IEnumerable<object> ReturnTrip(Vector2 patch)
        {
            var streamer = WorldStreamer.Instance;
            float s = FPSKitStreamSlice.TileSize;
            streamer.originShiftDistance = 150f;
            Log.AppendLine("RETURN TRIP AFTER AN ORIGIN SHIFT (shift distance lowered to 150 m for the test):");

            var probeAt = new Vector3(patch.x + s - 60f, 0f, patch.y + s * 0.5f);
            var probeBefore = ProbeAt(WorldStreamer.ToLocal(probeAt));
            int shiftsBefore = streamer.Shifts;

            var there = new Crossing { name = "shift: T00 -> T10", from = new Vector3(patch.x + 60f, 0f, patch.y + s * 0.5f), to = new Vector3(patch.x + 2 * s - 60f, 0f, patch.y + s * 0.5f) };
            var back = new Crossing { name = "shift: T10 -> T00 (return)", from = there.to, to = there.from };
            var stats = new Stats();
            foreach (var x in Walk(there, stats, checks: true)) yield return x;
            Log.AppendLine($"    origin now {Fmt(streamer.Origin)} after {streamer.Shifts - shiftsBefore} shift(s); T00 loaded: {streamer.IsLoaded(FPSKitStreamSlice.TileName(0, 0))}");
            foreach (var x in Walk(back, stats, checks: true)) yield return x;
            int shifts = streamer.Shifts - shiftsBefore;
            if (shifts < 1) Errors.Add("return trip: no origin shift happened");

            // T00 came back after the shift: in its true place?
            var t00 = TileTerrain(FPSKitStreamSlice.TileName(0, 0));
            if (t00 == null) Errors.Add("return trip: T00 is not loaded at the end of the return");
            else
            {
                var trueMin = WorldStreamer.ToTrue(t00.transform.position);
                float misplaced = new Vector2(trueMin.x - patch.x, trueMin.z - patch.y).magnitude;
                if (misplaced > 0.01f) Errors.Add($"return trip: T00 reloaded {misplaced:0.00} m out of place after the shift");
                Log.AppendLine($"    T00 reloaded at true ({trueMin.x:0.00}, {trueMin.z:0.00}), {misplaced * 100f:0.0} cm from its place; edge gap now {EdgeGapNow() * 100f:0.00} cm");
            }

            var probeAfter = ProbeAt(WorldStreamer.ToLocal(probeAt));
            Log.AppendLine($"    baked light probe at one true spot, before vs after {shifts} shift(s): {ProbeDifference(probeBefore, probeAfter)} (baked probes do not move with the world)");

            foreach (var x in SaveAndReload($"after {shifts} origin shift(s)")) yield return x;
            stats.Write(Log, "return trip");
        }

        // ================================================================== checks

        static readonly Dictionary<string, int> _loads = new Dictionary<string, int>();
        // Per tile: seconds from asking to in place (async load + activation), as WorldStreamer measures it. Reported, not judged:
        // a load is only a fault if the player outran it, which the no-ground and fall counts catch.
        static readonly Dictionary<string, List<float>> _loadSeconds = new Dictionary<string, List<float>>();
        static readonly Dictionary<string, int> _tileColliders = new Dictionary<string, int>();
        static readonly Dictionary<string, int> _tilePickups = new Dictionary<string, int>();

        static void OnTile(string scene, bool loaded)
        {
            if (!loaded) return;
            _loads.TryGetValue(scene, out int n);
            _loads[scene] = n + 1;
            var streamer = WorldStreamer.Instance;
            if (streamer != null)
            {
                if (!_loadSeconds.TryGetValue(scene, out var loadTimes)) _loadSeconds[scene] = loadTimes = new List<float>();
                loadTimes.Add(streamer.LastLoadSeconds);
            }
            var s = SceneManager.GetSceneByName(scene);
            int colliders = s.IsValid() ? s.GetRootGameObjects().Sum(r => r.GetComponentsInChildren<Collider>(true).Length) : -1;
            int pickups = s.IsValid() ? s.GetRootGameObjects().Sum(r => r.GetComponentsInChildren<Pickup>(true).Length + r.GetComponentsInChildren<GunPickup>(true).Length) : -1;
            if (_tilePickups.TryGetValue(scene, out int firstPickups) && firstPickups != pickups)
                Errors.Add($"{scene} arrived with {pickups} pickups, {firstPickups} the first time (a reward duplicated or lost by streaming)");
            else _tilePickups[scene] = pickups;
            if (_tileColliders.TryGetValue(scene, out int first))
            {
                if (first != colliders) Errors.Add($"{scene} arrived with {colliders} colliders, {first} the first time");
            }
            else _tileColliders[scene] = colliders;
        }

        static IEnumerable<string> DuplicateTiles()
        {
            var seen = new HashSet<string>();
            for (int i = 0; i < SceneManager.sceneCount; i++)
            {
                var s = SceneManager.GetSceneAt(i);
                if (s.name.StartsWith("DesertStream_T") && !seen.Add(s.name)) yield return s.name;
            }
        }

        static bool GroundUnder(Vector3 pos)
        {
            var motor = Motor();
            // A sphere the controller's width: standing on a stair nosing or a kerb's edge is still standing on something.
            var cc = motor.GetComponent<CharacterController>();
            float r = cc != null ? cc.radius * 0.9f : 0.3f;
            foreach (var hit in Physics.SphereCastAll(pos + Vector3.up * 1.2f, r, Vector3.down, 4f, ~0, QueryTriggerInteraction.Ignore))
                if (!hit.collider.transform.IsChildOf(motor.transform)) return true;
            return false;
        }

        static bool RayUnder(Vector3 pos)
        {
            var motor = Motor();
            foreach (var hit in Physics.RaycastAll(pos + Vector3.up * 1.2f, Vector3.down, 4f, ~0, QueryTriggerInteraction.Ignore))
                if (!hit.collider.transform.IsChildOf(motor.transform)) return true;
            return false;
        }

        static string SphereHitDetail(Vector3 pos)
        {
            var motor = Motor();
            var cc = motor.GetComponent<CharacterController>();
            float r = cc != null ? cc.radius * 0.9f : 0.3f;
            foreach (var hit in Physics.SphereCastAll(pos + Vector3.up * 1.2f, r, Vector3.down, 4f, ~0, QueryTriggerInteraction.Ignore))
            {
                if (hit.collider.transform.IsChildOf(motor.transform)) continue;
                var flat = new Vector2(hit.point.x - pos.x, hit.point.z - pos.z).magnitude;
                return $"{hit.collider.GetType().Name} '{hit.collider.name}' in {hit.collider.gameObject.scene.name}, touched {flat:0.00} m to the side, {pos.y - hit.point.y:0.00} m below the feet";
            }
            return "(nothing)";
        }

        static string NearbyColliders(Vector3 pos)
        {
            var motor = Motor();
            var near = Physics.OverlapSphere(pos, 3f, ~0, QueryTriggerInteraction.Ignore).Where(k => !k.transform.IsChildOf(motor.transform)).Take(6)
                .Select(k => $"{k.GetType().Name} '{k.name}' ({k.gameObject.scene.name})").ToArray();
            var st = WorldStreamer.Instance;
            return $"colliders within 3 m: {(near.Length > 0 ? string.Join(", ", near) : "none")}; tiles loaded: {(st != null ? string.Join(" ", st.LoadedTiles) : "-")}";
        }

        /// <summary>The loaded tiles' terrains against each other along every shared edge, in metres.</summary>
        static float EdgeGapNow()
        {
            var st = WorldStreamer.Instance;
            if (st == null) return 0f;
            float worst = 0f;
            var patch = PatchMin();
            float s = FPSKitStreamSlice.TileSize;
            void Edge(string a, string b, bool vertical, float at, float from)
            {
                var ta = TileTerrain(a); var tb = TileTerrain(b);
                if (ta == null || tb == null) return;
                for (float k = from; k <= from + s; k += 4f)
                {
                    var p = WorldStreamer.ToLocal(vertical ? new Vector3(at, 0f, k) : new Vector3(k, 0f, at));
                    worst = Mathf.Max(worst, Mathf.Abs(ta.SampleHeight(p) + ta.transform.position.y - tb.SampleHeight(p) - tb.transform.position.y));
                }
            }
            string T(int i, int j) => FPSKitStreamSlice.TileName(i, j);
            Edge(T(0, 0), T(1, 0), true, patch.x + s, patch.y);
            Edge(T(0, 1), T(1, 1), true, patch.x + s, patch.y + s);
            Edge(T(0, 0), T(0, 1), false, patch.y + s, patch.x);
            Edge(T(1, 0), T(1, 1), false, patch.y + s, patch.x + s);
            return worst;
        }

        static Terrain TileTerrain(string scene)
        {
            var s = SceneManager.GetSceneByName(scene);
            if (!s.IsValid() || !s.isLoaded) return null;
            return s.GetRootGameObjects().SelectMany(r => r.GetComponentsInChildren<Terrain>()).FirstOrDefault();
        }

        static int Pickups() =>
            UnityEngine.Object.FindObjectsByType<Pickup>(FindObjectsSortMode.None).Length +
            UnityEngine.Object.FindObjectsByType<GunPickup>(FindObjectsSortMode.None).Length;

        // ================================================================== paths

        static bool FindPath(Crossing c, out Vector3[] corners, out float nearCorner)
        {
            corners = null;
            nearCorner = 0f;
            var path = new NavMeshPath();
            var along = c.corner ? new Vector3(1f, 0f, -1f).normalized : Vector3.Cross(Vector3.up, (c.to - c.from).normalized);
            float straight = Vector3.Distance(c.from, c.to);
            Vector3[] best = null;
            float bestScore = float.MaxValue, bestNear = 0f;
            foreach (float o in new[] { 0f, 10f, -10f, 20f, -20f, 35f, -35f, 50f, -50f, 60f, -60f })
            {
                var a = WorldStreamer.ToLocal(c.from + along * o);
                var b = WorldStreamer.ToLocal(c.to + along * o);
                if (!Sample(a, out var na) || !Sample(b, out var nb)) continue;
                if (!NavMesh.CalculatePath(na, nb, NavMesh.AllAreas, path) || path.status != NavMeshPathStatus.PathComplete) continue;
                float length = 0f;
                for (int i = 1; i < path.corners.Length; i++) length += Vector3.Distance(path.corners[i - 1], path.corners[i]);
                if (length > straight * 2.2f) continue;
                var patch = PatchMin();
                var centre = WorldStreamer.ToLocal(new Vector3(patch.x + FPSKitStreamSlice.TileSize, 0f, patch.y + FPSKitStreamSlice.TileSize));
                float near = path.corners.Zip(path.corners.Skip(1), (p, q) => SegmentDistance(centre, p, q)).Min();
                float score = c.corner ? near * 4f + length * 0.1f : length;
                if (score < bestScore) { bestScore = score; best = path.corners.Select(WorldStreamer.ToTrue).ToArray(); bestNear = near; }
                if (!c.corner) break;
            }
            corners = best;
            nearCorner = bestNear;
            return best != null && best.Length >= 2;
        }

        static bool Sample(Vector3 p, out Vector3 at)
        {
            at = p;
            if (!NavMesh.SamplePosition(p + Vector3.up * 50f, out var hit, 60f, NavMesh.AllAreas) &&
                !NavMesh.SamplePosition(p, out hit, 15f, NavMesh.AllAreas)) return false;
            if (new Vector2(hit.position.x - p.x, hit.position.z - p.z).magnitude > 15f) return false;
            at = hit.position;
            return true;
        }

        static float SegmentDistance(Vector3 p, Vector3 a, Vector3 b)
        {
            var ab = new Vector2(b.x - a.x, b.z - a.z); var ap = new Vector2(p.x - a.x, p.z - a.z);
            float t = ab.sqrMagnitude > 0f ? Mathf.Clamp01(Vector2.Dot(ap, ab) / ab.sqrMagnitude) : 0f;
            return (ap - ab * t).magnitude;
        }

        // ================================================================== waiting

        /// <summary>Until the player is not held for a tile (or there is no streamer), at most <paramref name="seconds"/>.</summary>
        static IEnumerable<object> Ready(double seconds)
        {
            double start = Time.realtimeSinceStartupAsDouble, until = start + seconds;
            while (Time.realtimeSinceStartupAsDouble < until)
            {
                if (IsReady()) yield break;
                yield return null;
            }
            // Still a failure at the limit, as before. Before failing, keep watching (at most 120 s more) only to say *why*: which
            // condition was unmet, what the streamer had loaded, and when, if ever, the ground did become ready (2026-12-07: on the
            // cloud machine this failed with no detail, and a slower machine and a hold that never releases need different fixes).
            string atLimit = ReadyState(start);
            double watchUntil = Time.realtimeSinceStartupAsDouble + 120.0;
            double readyAt = -1;
            int frames = 0;
            while (Time.realtimeSinceStartupAsDouble < watchUntil)
            {
                if (IsReady()) { readyAt = Time.realtimeSinceStartupAsDouble - start; break; }
                frames++;
                yield return null;
            }
            throw new Exception($"the ground under the player was not ready in {seconds:0} s. At the limit: {atLimit}. " +
                (readyAt >= 0 ? $"It became ready at {readyAt:0.0} s ({ReadyState(start)})."
                              : $"Still not ready {Time.realtimeSinceStartupAsDouble - start:0} s in, after {frames} more frames: {ReadyState(start)}."));
        }

        static bool IsReady()
        {
            var st = WorldStreamer.Instance;
            return UnityEngine.Object.FindAnyObjectByType<PlayerMotor>() != null && WorldDirector.Instance != null && (st == null || !st.Holding);
        }

        static string ReadyState(double start)
        {
            var st = WorldStreamer.Instance;
            var motor = UnityEngine.Object.FindAnyObjectByType<PlayerMotor>();
            string s = $"t={Time.realtimeSinceStartupAsDouble - start:0.0} s, game time {Time.timeSinceLevelLoad:0.0} s, player {(motor != null ? "present" : "MISSING")}, " +
                       $"world director {(WorldDirector.Instance != null ? "present" : "MISSING")}";
            if (st == null) return s + ", no streamer";
            Vector3 truePos = motor != null ? motor.transform.position + st.Origin : Vector3.zero;
            var under = st.tiles.FirstOrDefault(t => t.Contains(truePos));
            return s + $", streamer holding={st.Holding}, tile under the player {(under != null ? under.scene : "none")} " +
                   $"(loaded={(under != null && st.IsLoaded(under.scene))}), loaded tiles [{string.Join(" ", st.LoadedTiles)}], " +
                   $"loads completed {st.LoadsCompleted}, last load {st.LastLoadSeconds:0.0} s, scenes open {SceneManager.sceneCount}";
        }

        static IEnumerable<object> Iter(IEnumerator e) { while (e.MoveNext()) yield return e.Current; }

        // ================================================================== measuring

        static long Rss() => ProcStatus("VmRSS:");
        static long Hwm() => ProcStatus("VmHWM:");

        static long ProcStatus(string key)
        {
            try
            {
                foreach (var line in File.ReadLines("/proc/self/status"))
                    if (line.StartsWith(key))
                        return long.Parse(new string(line.Substring(key.Length).Where(char.IsDigit).ToArray())) * 1024L;
            }
            catch (Exception) { /* not Linux: memory from Unity only */ }
            return 0L;
        }

        static UnityEngine.Rendering.SphericalHarmonicsL2 ProbeAt(Vector3 local)
        {
            LightProbes.GetInterpolatedProbe(local, null, out var sh);
            return sh;
        }

        static string ProbeDifference(UnityEngine.Rendering.SphericalHarmonicsL2 a, UnityEngine.Rendering.SphericalHarmonicsL2 b)
        {
            if (LightmapSettings.lightProbes == null || LightmapSettings.lightProbes.count == 0)
                return "no baked probes loaded in the prototype's base (its lighting was not carried)";
            float d = 0f, m = 0f;
            for (int c = 0; c < 3; c++) for (int k = 0; k < 9; k++) { d += Mathf.Abs(a[c, k] - b[c, k]); m += Mathf.Abs(a[c, k]); }
            return $"{(m > 0f ? d / m * 100f : 0f):0}% different";
        }

        // ================================================================== small things

        static PlayerMotor Motor() => UnityEngine.Object.FindAnyObjectByType<PlayerMotor>() ?? throw new Exception("no PlayerMotor");
        static Health PlayerHealth() => (Motor().GetComponentInParent<Health>() ?? Motor().GetComponentInChildren<Health>()) ?? throw new Exception("no player Health");

        static string Describe()
        {
            var m = UnityEngine.Object.FindAnyObjectByType<PlayerMotor>();
            return m != null ? $"true {Fmt(WorldStreamer.ToTrue(m.transform.position))}" : "(no player)";
        }

        static string Fmt(Vector3 v) => $"({v.x:0.0}, {v.y:0.0}, {v.z:0.0})";

        static void Borrow()
        {
            _hadWorld = File.Exists(WorldSave.FilePath);
            _savedWorld = _hadWorld ? File.ReadAllText(WorldSave.FilePath) : null;
            _coins = PlayerPrefs.GetInt("FPSKit.Coins", 0);
            _earned = PlayerPrefs.GetInt("FPSKit.CoinsEarned", 0);
            _borrowed = true;
        }

        static void GiveBack()
        {
            if (!_borrowed) return;
            _borrowed = false;
            try
            {
                if (_hadWorld) File.WriteAllText(WorldSave.FilePath, _savedWorld);
                else if (File.Exists(WorldSave.FilePath)) File.Delete(WorldSave.FilePath);
            }
            catch (Exception e) { Debug.LogError($"[FPSKitBatch] could not restore {WorldSave.FilePath}: {e.Message}"); }
            PlayerPrefs.SetInt("FPSKit.Coins", _coins);
            PlayerPrefs.SetInt("FPSKit.CoinsEarned", _earned);
            PlayerPrefs.Save();
        }

        static void Detach()
        {
            EditorApplication.update -= Tick;
            if (EditorApplication.isPlaying)
            {
                Time.captureDeltaTime = _capture;
                NetSession.Stop();
                WorldSession.Leave();
            }
            GiveBack();
            FPSKitPlayMode.RestoreStartScene();
            FPSKitSceneRegistry.Unregister();
        }

        static void Finish()
        {
            Detach();
            Directory.CreateDirectory(ReportDir);
            if (_prototype && _integrated)
            {
                if (_autosaves == 0) Errors.Add("integrated: no autosave happened during the walk");
                Log.AppendLine($"  integrated: {_autosaves} autosaves landed during crossings, each checked against the player's true position");
            }
            if (_prototype) Log.AppendLine($"  frames where only the controller-wide sphere found ground (the first run's centre ray would have missed): {_rayOnlyMisses}");
            string file = $"{ReportDir}/{(_prototype ? (_integrated ? "stream_integrated" : "stream") : "baseline")}.txt";
            var problems = new StringBuilder();
            foreach (var e in Errors) problems.Append($"\n  - {e}");
            string verdict = !_prototype ? "desert baseline measured" : Errors.Count > 0 ? $"verify desert stream{(_integrated ? " (integrated)" : "")} FAILED:{problems}" : $"verify desert stream{(_integrated ? " (integrated)" : "")} passed";
            if (!_prototype && Errors.Count > 0) verdict += $" (with problems:{problems})";
            if (Notes.Count > 0) Log.AppendLine("Notes (not streaming faults):\n  " + string.Join("\n  ", Notes));
            File.WriteAllText(file, verdict + "\n" + Log);
            if (_prototype && Errors.Count > 0) { Debug.LogError($"[FPSKitBatch] {verdict}\n{Log}"); EditorApplication.Exit(1); return; }
            Debug.Log($"[FPSKitBatch] {verdict}\n{Log}");
            EditorApplication.Exit(0);
        }
    }
}
#endif
