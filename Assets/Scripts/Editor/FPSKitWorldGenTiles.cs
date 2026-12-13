#if UNITY_EDITOR
using System;
using System.Collections;
using System.Collections.Generic;
using System.Diagnostics;
using System.IO;
using System.Linq;
using UnityEditor;
using UnityEditor.SceneManagement;
using UnityEngine;
using UnityEngine.Rendering;
using UnityEngine.SceneManagement;
using Debug = UnityEngine.Debug;

namespace FPSKit.EditorTools
{
    /// <summary>
    /// G1.4: per-tile merge and publish (Docs/G1_PLAN.md). It generates the first neighbourhood (8 x 8 cells, 4 x 4 tiles
    /// of 256 m) into a persistent store (<c>Build/WorldGen/store</c>), then merges each tile's published cell outputs
    /// into one mesh. Ground and massing share one vertex-coloured material, so each tile is one draw. The tiles are
    /// written to the git-ignored <c>Assets/FPSKit_Generated/WorldG1/</c>, with a scene that holds them.
    ///
    /// Incremental: a tile is rebuilt only when the hash of its cells' published outputs changed (<c>tiles.json</c>).
    /// Scene coordinates are basin metres minus the neighbourhood origin, so the floats stay small (the per-client
    /// origin of WORLD_ARCHITECTURE.md comes later with streaming).
    ///
    /// <see cref="MeasureWalk"/> is the G1.4 laptop walk. **It runs only when Ishaan picks the time**: it needs graphics,
    /// mains power and a cool laptop. No check calls it.
    /// </summary>
    public static class FPSKitWorldGenTiles
    {
        public const string OutDir = "Assets/FPSKit_Generated/WorldG1";
        public static string ScenePath => OutDir + "/WorldG1Tiles.unity";
        static string StoreRoot => Path.Combine(WorldGenMap.ProjectRoot, "Build", "WorldGen", "store");
        static string TilesJson => Path.Combine(WorldGenMap.ProjectRoot, "Build", "WorldGen", "tiles.json");

        [Serializable] public class TileRec { public string tile, sourceHash, meshPath; public int vertices, triangles, elements; public List<string> ids = new List<string>(); }
        [Serializable] public class TileIndex { public string generation; public double originX, originZ, ground; public List<TileRec> tiles = new List<TileRec>(); }

        [Serializable]
        public class BuildReport
        {
            public bool ok;
            public string utc, machine, error;
            public int cells, tiles, tilesRebuilt, tilesKept, slotsInArea, idsInTiles, drawCallsEstimate;
            public long vertices, triangles, meshBytesOnDisk;
            public double generateMs, mergeMs, secondPassMs;
            public int secondPassRebuilt, secondPassGenerated;
            public List<string> notes = new List<string>();
        }

        public static int Build()
        {
            var rep = new BuildReport { utc = DateTime.UtcNow.ToString("o"), machine = Environment.MachineName + ", " + Environment.ProcessorCount + " CPUs" };
            try
            {
                var map = WorldGenMap.Load();
                var frozen = WorldGenMap.LoadFrozen();
                var cells = WorldGen.NeighbourhoodArea(map);
                rep.cells = cells.Count;
                var opt = new WorldGen.Options { Store = new WorldGen.Store(StoreRoot), Map = map, Frozen = frozen, Cells = cells, Workers = Math.Min(4, Environment.ProcessorCount) };
                var g = WorldGen.Run(opt);
                rep.generateMs = g.wallMs;
                if (!g.ok) throw new Exception("generation failed: " + (g.error ?? string.Join("; ", g.notes.Take(5))));
                var sw = Stopwatch.StartNew();
                var (built, kept, index) = Merge(opt, map);
                rep.mergeMs = sw.Elapsed.TotalMilliseconds;
                rep.tilesRebuilt = built; rep.tilesKept = kept;
                rep.tiles = index.tiles.Count;
                rep.vertices = index.tiles.Sum(t => (long)t.vertices);
                rep.triangles = index.tiles.Sum(t => (long)t.triangles);
                rep.drawCallsEstimate = index.tiles.Count;
                rep.meshBytesOnDisk = index.tiles.Sum(t => new FileInfo(Path.Combine(WorldGenMap.ProjectRoot, t.meshPath)).Length);
                var inTiles = new HashSet<string>(index.tiles.SelectMany(t => t.ids));
                var area = map.slots.Where(s => cells.Any(c => c.I == WorldGrid.Index(s.cx, WorldGrid.CellM) && c.J == WorldGrid.Index(s.cz, WorldGrid.CellM))).ToList();
                rep.slotsInArea = area.Count; rep.idsInTiles = inTiles.Count;
                var lost = area.Where(s => !inTiles.Contains(s.id)).Select(s => s.id).ToList();
                if (lost.Count > 0) rep.notes.Add("ids missing from the tiles: " + string.Join(" ", lost.Take(20)));
                var lostFrozen = frozen.generationIds.Where(id => area.Any(s => s.id == id) && !inTiles.Contains(id)).ToList();

                // incremental: a second pass with nothing changed must regenerate and rebuild nothing
                sw.Restart();
                var g2 = WorldGen.Run(opt);
                var (built2, _, _) = Merge(opt, map);
                rep.secondPassMs = sw.Elapsed.TotalMilliseconds;
                rep.secondPassGenerated = g2.generated; rep.secondPassRebuilt = built2;

                rep.ok = lost.Count == 0 && lostFrozen.Count == 0 && g2.ok && g2.generated == 0 && built2 == 0 && File.Exists(ScenePath);
                Debug.Log($"[WorldGenTiles] {(rep.ok ? "PASS" : "FAIL")}: {rep.tiles} tiles ({built} built, {kept} kept), {rep.vertices} vertices, {rep.triangles} triangles, " +
                          $"{rep.idsInTiles}/{rep.slotsInArea} slot ids in the tiles, {rep.meshBytesOnDisk / 1024} KB of mesh; generate {rep.generateMs:F0} ms, merge {rep.mergeMs:F0} ms; " +
                          $"second pass {rep.secondPassGenerated} generated, {rep.secondPassRebuilt} rebuilt, {rep.secondPassMs:F0} ms");
            }
            catch (Exception e) { rep.ok = false; rep.error = e.ToString(); Debug.LogError("[WorldGenTiles] FAILED: " + e); }
            Directory.CreateDirectory(Path.GetDirectoryName(TilesJson));
            File.WriteAllText(Path.Combine(Path.GetDirectoryName(TilesJson), "g1-tiles.json"), JsonUtility.ToJson(rep, true));
            return rep.ok ? 0 : 1;
        }

        static (int built, int kept, TileIndex index) Merge(WorldGen.Options opt, WorldGenMap.Map map)
        {
            var old = File.Exists(TilesJson) ? JsonUtility.FromJson<TileIndex>(File.ReadAllText(TilesJson)) : new TileIndex();
            var oldBy = old.tiles.ToDictionary(t => t.tile);
            var index = new TileIndex { generation = "G1", originX = map.neighbourhood.x, originZ = map.neighbourhood.z, ground = map.neighbourhood.ground };
            Vector3 origin = new Vector3((float)map.neighbourhood.x, (float)map.neighbourhood.ground, (float)map.neighbourhood.z);
            Directory.CreateDirectory(Path.Combine(WorldGenMap.ProjectRoot, OutDir, "Tiles"));
            var mat = EnsureMaterial();
            int built = 0, kept = 0;
            foreach (var group in opt.Cells.GroupBy(c => c.Tile).OrderBy(gp => gp.Key, StringComparer.Ordinal))
            {
                var parts = new List<byte[]>();
                var hb = new WorldGen.Bytes();
                foreach (var c in group.OrderBy(c => c.J).ThenBy(c => c.I))
                    foreach (var st in new[] { "surface", "massing" })
                    {
                        var p = Path.Combine(opt.Store.PublishedRegion(c.Region), st, c.Name + ".bin");
                        var b = File.ReadAllBytes(p);
                        parts.Add(b);
                        hb.S(st).S(c.Name).S(WorldGen.Sha(b));
                    }
                string src = WorldGen.Sha(hb.Done());
                string meshPath = $"{OutDir}/Tiles/{group.Key}.asset";
                if (oldBy.TryGetValue(group.Key, out var prev) && prev.sourceHash == src && AssetDatabase.LoadAssetAtPath<Mesh>(meshPath) != null)
                { index.tiles.Add(prev); kept++; continue; }

                var verts = new List<Vector3>(); var cols = new List<Color32>(); var tris = new List<int>(); var ids = new List<string>();
                foreach (var b in parts)
                {
                    var d = WorldGen.MeshBytes.Read(b);
                    int baseV = verts.Count;
                    verts.AddRange(d.verts.Select(v => v - origin));
                    cols.AddRange(d.cols);
                    tris.AddRange(d.tris.Select(i => i + baseV));
                    ids.AddRange(d.elements.Select(e => e.id));
                }
                var mesh = new Mesh { name = group.Key, indexFormat = verts.Count > 65000 ? IndexFormat.UInt32 : IndexFormat.UInt16 };
                mesh.SetVertices(verts); mesh.SetColors(cols); mesh.SetTriangles(tris, 0);
                mesh.RecalculateNormals(); mesh.RecalculateBounds();
                // flat-shaded look comes from the split vertices of each face; no UVs (G1 is a framework test, not art)
                var existing = AssetDatabase.LoadAssetAtPath<Mesh>(meshPath);
                if (existing != null) { existing.Clear(); EditorUtility.CopySerialized(mesh, existing); }
                else AssetDatabase.CreateAsset(mesh, meshPath);
                index.tiles.Add(new TileRec { tile = group.Key, sourceHash = src, meshPath = meshPath, vertices = verts.Count, triangles = tris.Count / 3, elements = ids.Count, ids = ids.OrderBy(x => x, StringComparer.Ordinal).ToList() });
                built++;
            }
            AssetDatabase.SaveAssets();
            if (built > 0 || !File.Exists(ScenePath)) WriteScene(index, mat);
            File.WriteAllText(TilesJson, JsonUtility.ToJson(index, true));
            return (built, kept, index);
        }

        static Material EnsureMaterial()
        {
            string p = OutDir + "/WorldG1Ground.mat";
            var m = AssetDatabase.LoadAssetAtPath<Material>(p);
            if (m != null) return m;
            var sh = Shader.Find("Universal Render Pipeline/Particles/Simple Lit") ?? Shader.Find("Universal Render Pipeline/Particles/Unlit") ?? Shader.Find("Sprites/Default");
            m = new Material(sh) { name = "WorldG1Ground", enableInstancing = false };
            AssetDatabase.CreateAsset(m, p);
            return m;
        }

        static void WriteScene(TileIndex index, Material mat)
        {
            var scene = EditorSceneManager.NewScene(NewSceneSetup.DefaultGameObjects, NewSceneMode.Single);
            var root = new GameObject("WorldG1 tiles");
            foreach (var t in index.tiles)
            {
                var go = new GameObject(t.tile);
                go.transform.SetParent(root.transform, false);
                go.isStatic = true;
                var mesh = AssetDatabase.LoadAssetAtPath<Mesh>(t.meshPath);
                go.AddComponent<MeshFilter>().sharedMesh = mesh;
                var mr = go.AddComponent<MeshRenderer>();
                mr.sharedMaterial = mat;
                mr.shadowCastingMode = ShadowCastingMode.On;
                go.AddComponent<MeshCollider>().sharedMesh = mesh;
            }
            var cam = Camera.main;
            if (cam != null) { cam.transform.position = new Vector3(384, 1.7f, 384); cam.farClipPlane = 1500; }
            EditorSceneManager.SaveScene(scene, ScenePath);
        }

        // ================================================================== G1.4 laptop walk (ONLY when Ishaan picks the time)

        /// <summary>The camera walks a fixed loop through the neighbourhood's streets at sprint speed, 1.7 m above the generated
        /// ground, for a fixed time. It records each frame. This is a camera-only walk: no player, enemies or population, so
        /// it measures the cost of the tiles. The 74.6 ms whole-desert figure was measured with the full M1 game running,
        /// so the report states that difference. Run as
        /// <c>UNITY_GRAPHICS=1 Tools/unity-batch.sh FPSKitBatch.MeasureWorldTiles</c> on mains (benchmarks-need-mains).</summary>
        public static void MeasureWalk()
        {
            if (!File.Exists(ScenePath)) { Debug.LogError("[WorldGenTiles] no tiles scene: run FPSKitBatch.BuildWorldTiles first"); FPSKitBatch.Exit(1); return; }
            EditorSceneManager.OpenScene(ScenePath, OpenSceneMode.Single);
            FPSKitPlayMode.SuspendStartScene();
            _frames.Clear();
            _walkStart = -1;
            EditorApplication.playModeStateChanged -= OnPlay;
            EditorApplication.playModeStateChanged += OnPlay;
            EditorApplication.isPlaying = true;
        }

        static readonly List<float> _frames = new List<float>();
        static double _walkStart;
        const float WalkSeconds = 120f, Speed = 8f;

        static void OnPlay(PlayModeStateChange s)
        {
            if (s != PlayModeStateChange.EnteredPlayMode) return;
            EditorApplication.playModeStateChanged -= OnPlay;
            var go = new GameObject("G1 walk");
            go.AddComponent<WalkDriver>();
        }

        /// <summary>A loop of street corners inside the 768 m neighbourhood (scene metres).</summary>
        static readonly Vector2[] Loop = { new Vector2(120, 120), new Vector2(650, 120), new Vector2(650, 650), new Vector2(120, 650), new Vector2(384, 384), new Vector2(120, 120) };

        class WalkDriver : MonoBehaviour
        {
            float _t, _d;
            IEnumerator Start()
            {
                var cam = Camera.main;
                for (int i = 0; i < 30; i++) yield return null;   // warm-up frames are not counted
                float total = 0; for (int i = 1; i < Loop.Length; i++) total += Vector2.Distance(Loop[i - 1], Loop[i]);
                while (_t < WalkSeconds)
                {
                    _t += Time.unscaledDeltaTime;
                    _frames.Add(Time.unscaledDeltaTime * 1000f);
                    _d = (_d + Speed * Time.unscaledDeltaTime) % total;
                    float d = _d; int k = 1;
                    while (k < Loop.Length - 1 && d > Vector2.Distance(Loop[k - 1], Loop[k])) { d -= Vector2.Distance(Loop[k - 1], Loop[k]); k++; }
                    var p = Vector2.Lerp(Loop[k - 1], Loop[k], d / Mathf.Max(0.01f, Vector2.Distance(Loop[k - 1], Loop[k])));
                    var dir = (Loop[k] - Loop[k - 1]).normalized;
                    float y = Physics.Raycast(new Vector3(p.x, 500, p.y), Vector3.down, out var hit, 1000) ? hit.point.y : 0;
                    cam.transform.SetPositionAndRotation(new Vector3(p.x, y + 1.7f, p.y), Quaternion.LookRotation(new Vector3(dir.x, 0, dir.y)));
                    yield return null;
                }
                var sorted = _frames.OrderBy(f => f).ToList();
                float P(float q) => sorted[Mathf.Clamp((int)(q * sorted.Count), 0, sorted.Count - 1)];
                string line = $"G1.4 walk: {sorted.Count} frames over {WalkSeconds:F0} s; mean {sorted.Average():F1} ms, p50 {P(0.5f):F1}, p95 {P(0.95f):F1}, p99 {P(0.99f):F1}, " +
                              $"max {sorted.Last():F1} ms; baseline (whole desert, full M1 game) 74.6 ms; {SystemInfo.graphicsDeviceName}; camera-only walk";
                Debug.Log("[WorldGenTiles] " + line);
                File.WriteAllText(Path.Combine(WorldGenMap.ProjectRoot, "Build", "WorldGen", "g1-walk.txt"), line + "\n");
                EditorApplication.isPlaying = false;
                EditorApplication.delayCall += () => FPSKitBatch.Exit(0);
            }
        }
    }
}
#endif
