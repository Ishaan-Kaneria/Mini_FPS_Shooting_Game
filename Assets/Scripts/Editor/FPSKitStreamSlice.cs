#if UNITY_EDITOR
using System;
using System.Collections.Generic;
using System.IO;
using System.Linq;
using System.Text;
using Unity.AI.Navigation;
using UnityEditor;
using UnityEditor.SceneManagement;
using UnityEngine;
using UnityEngine.AI;
using UnityEngine.SceneManagement;

namespace FPSKit.EditorTools
{
    /// <summary>
    /// The phase 2b prototype's generator: cuts a 2 x 2 patch of 256 m tiles out of the built desert
    /// (Docs/PHASE1_DESIGN.md section 1). Reads the saved DesertOutpost scene and never writes it: everything goes to
    /// <see cref="OutDir"/>, which is regenerable and git-ignored.
    ///
    ///   - <b>Ground:</b> each tile gets its own Terrain, resampled from the town's at 1 m on the same world grid, so
    ///     two tiles sample a shared edge at the same points and meet exactly. The town's terrain is copied with a
    ///     hole cut over the patch and stays in the base scene.
    ///   - <b>Things:</b> a node moves to a tile when everything under it lies inside that tile. Anything that crosses
    ///     a tile edge stays in the base, as does anything that moves or runs the game (people, cars, loose props,
    ///     pickups, directors, cameras, lights that light everything, probes, the navmesh), anything a node elsewhere
    ///     points at (cross-scene references cannot be saved), and anything whose parent's scale would shear it.
    ///   - <b>Base:</b> the rest of the desert, with a <see cref="WorldStreamer"/> listing the tiles. Static batching
    ///     is cleared in all five scenes: a batched mesh cannot move with an origin shift.
    ///
    /// The navmesh is the desert's one baked surface, kept whole in the base (per-tile navmesh is for the full
    /// build). Lighting is not carried: these scenes are for loading, collision and memory, not for looking at.
    /// Report: OutDir/manifest.txt. Run: FPSKitBatch.BuildDesertStreamPatch [-fpskitPatch "x,z"] (the south-west corner).
    /// </summary>
    public static class FPSKitStreamSlice
    {
        public const string SourceScene = "Assets/FPSKit_Generated/Scenes/DesertOutpost.unity";
        public const string OutDir = "Assets/FPSKit_Generated/Stream";
        public const string BaseName = "DesertStream_Base";
        public const float TileSize = 256f;
        public const int TileRes = 257;          // 1 m heights
        public const int TileSplat = 256;

        public static string BasePath => $"{OutDir}/{BaseName}.unity";
        public static string TileName(int i, int j) => $"DesertStream_T{i}{j}";
        public static string TilePath(int i, int j) => $"{OutDir}/{TileName(i, j)}.unity";

        /// <summary>Components that pin a node (and every node above it) to the base scene, by type name.</summary>
        static readonly HashSet<string> PinnedTypes = new HashSet<string>
        {
            "Camera", "AudioListener", "Canvas", "CharacterController", "NavMeshAgent", "NavMeshSurface", "NavMeshLink",
            "ReflectionProbe", "LightProbeGroup", "Volume", "Terrain", "TerrainCollider",
            "LevelManager", "GameDirector", "WorldDirector", "WorldStreamer", "RoomScenes", "TrafficDirector", "PoliceDirector",
            "Civilian", "CivilianLife", "TrafficCar", "DrivableCar", "CarWreck", "VehicleDriver", "LooseProp",
            "Pickup", "GunPickup", "EnemyAI", "EnemyBrain", "PlayerMotor", "IndoorReflections", "HUDController",
        };

        class Plan
        {
            public readonly Dictionary<Transform, int> assigned = new Dictionary<Transform, int>();
            public int spanning, pinnedByType, pinnedByRef, pinnedByShear, pinnedByPrefab, unpacked, outside;
            public readonly List<(string name, float size)> spanningList = new List<(string, float)>();
        }

        // ==================================================================
        public static void Build(Vector2 patchMin)
        {
            if (!File.Exists(SourceScene)) throw new Exception($"{SourceScene} does not exist: build the desert first");
            var log = new StringBuilder();
            log.AppendLine($"Desert stream patch: 2 x 2 tiles of {TileSize} m, south-west corner ({patchMin.x}, {patchMin.y}); source {SourceScene}");

            // A clean output folder: nothing from an earlier patch survives into this one.
            if (AssetDatabase.IsValidFolder(OutDir)) AssetDatabase.DeleteAsset(OutDir);
            AssetDatabase.CreateFolder("Assets/FPSKit_Generated", "Stream");

            var source = EditorSceneManager.OpenScene(SourceScene, OpenSceneMode.Single);
            var town = UnityEngine.Object.FindObjectsByType<Terrain>(FindObjectsSortMode.None).FirstOrDefault(t => t.name == "TownTerrain");
            if (town == null) throw new Exception("the desert has no TownTerrain");

            // ---- the tile scenes, each with its own ground
            var tiles = new Scene[2, 2];
            var tileTerrains = new Terrain[2, 2];
            for (int i = 0; i < 2; i++)
                for (int j = 0; j < 2; j++)
                {
                    var min = patchMin + new Vector2(i * TileSize, j * TileSize);
                    tiles[i, j] = EditorSceneManager.NewScene(NewSceneSetup.EmptyScene, NewSceneMode.Additive);
                    SceneManager.SetActiveScene(tiles[i, j]);
                    var root = new GameObject($"Tile_{i}{j}");
                    tileTerrains[i, j] = MakeTileTerrain(town, min, $"{OutDir}/{TileName(i, j)}_Ground.asset", root.transform);
                    // Unity makes the next scene only once this one has a file: saved now with its ground, again at the end.
                    EditorSceneManager.SaveScene(tiles[i, j], TilePath(i, j));
                }
            SceneManager.SetActiveScene(source);

            // ---- the town's ground with the patch cut out
            CutPatchHole(town, patchMin, $"{OutDir}/TownTerrain_Outer.asset");

            // ---- what goes where
            var plan = new Plan();
            var patch = new Rect(patchMin, Vector2.one * TileSize * 2f);
            foreach (var rootGo in source.GetRootGameObjects())
                if (rootGo != town.gameObject) Assign(rootGo.transform, patchMin, patch, plan);
            ResolveReferences(source, plan);

            // ---- move
            var tileRoots = new Transform[2, 2];
            for (int i = 0; i < 2; i++) for (int j = 0; j < 2; j++) tileRoots[i, j] = tiles[i, j].GetRootGameObjects()[0].transform;
            foreach (var kv in plan.assigned.OrderBy(k => Depth(k.Key)).ToList())
            {
                var node = kv.Key;
                if (node == null || !plan.assigned.ContainsKey(node)) continue;
                var before = node.localToWorldMatrix;
                var parent = node.parent;
                int sibling = node.GetSiblingIndex();
                node.SetParent(null, true);
                // A node Unity would not unparent (still inside a prefab instance) stays where it is, whole.
                if (node.parent != null) { plan.assigned.Remove(node); plan.pinnedByPrefab++; continue; }
                if (!SameMatrix(before, node.localToWorldMatrix))
                {
                    node.SetParent(parent, true);
                    node.SetSiblingIndex(sibling);
                    plan.assigned.Remove(node);
                    plan.pinnedByShear++;
                    continue;
                }
                int cell = kv.Value;
                SceneManager.MoveGameObjectToScene(node.gameObject, tiles[cell / 2, cell % 2]);
                node.SetParent(tileRoots[cell / 2, cell % 2], true);
            }

            // ---- no static batching anywhere (an origin shift moves everything)
            int unbatched = 0;
            void Unbatch(Scene s)
            {
                foreach (var root in s.GetRootGameObjects())
                    foreach (var t in root.GetComponentsInChildren<Transform>(true))
                    {
                        var flags = GameObjectUtility.GetStaticEditorFlags(t.gameObject);
                        if ((flags & StaticEditorFlags.BatchingStatic) == 0) continue;
                        GameObjectUtility.SetStaticEditorFlags(t.gameObject, flags & ~StaticEditorFlags.BatchingStatic);
                        unbatched++;
                    }
            }
            Unbatch(source);
            for (int i = 0; i < 2; i++) for (int j = 0; j < 2; j++) Unbatch(tiles[i, j]);

            // ---- the streamer, in the base
            var streamerGo = new GameObject("WorldStreamer");
            SceneManager.MoveGameObjectToScene(streamerGo, source);
            var streamer = streamerGo.AddComponent<WorldStreamer>();
            var list = new List<WorldStreamer.Tile>();
            for (int i = 0; i < 2; i++)
                for (int j = 0; j < 2; j++)
                    list.Add(new WorldStreamer.Tile { scene = TileName(i, j), min = patchMin + new Vector2(i * TileSize, j * TileSize), size = TileSize });
            streamer.tiles = list.ToArray();

            // ---- edges: the two terrains either side of each shared edge must give the same height
            log.AppendLine("\nShared edges (height difference between the two tiles' terrains, sampled every 0.5 m):");
            float worst = 0f;
            worst = Mathf.Max(worst, EdgeGap(tileTerrains[0, 0], tileTerrains[1, 0], vertical: true, patchMin.x + TileSize, patchMin.y, patchMin.y + TileSize, log, "T00|T10"));
            worst = Mathf.Max(worst, EdgeGap(tileTerrains[0, 1], tileTerrains[1, 1], vertical: true, patchMin.x + TileSize, patchMin.y + TileSize, patchMin.y + 2 * TileSize, log, "T01|T11"));
            worst = Mathf.Max(worst, EdgeGap(tileTerrains[0, 0], tileTerrains[0, 1], vertical: false, patchMin.y + TileSize, patchMin.x, patchMin.x + TileSize, log, "T00|T01"));
            worst = Mathf.Max(worst, EdgeGap(tileTerrains[1, 0], tileTerrains[1, 1], vertical: false, patchMin.y + TileSize, patchMin.x + TileSize, patchMin.x + 2 * TileSize, log, "T10|T11"));
            log.AppendLine($"  worst {worst * 100f:0.000} cm");

            // ---- report the split
            log.AppendLine("\nTiles:");
            for (int i = 0; i < 2; i++)
                for (int j = 0; j < 2; j++)
                {
                    var s = tiles[i, j];
                    var all = s.GetRootGameObjects().SelectMany(r => r.GetComponentsInChildren<Transform>(true)).ToList();
                    log.AppendLine($"  {TileName(i, j)}: {all.Count} objects, {all.Count(t => t.GetComponent<Renderer>())} renderers, " +
                                   $"{all.Count(t => t.GetComponent<Collider>())} colliders, {plan.assigned.Count(k => k.Value == i * 2 + j)} moved nodes");
                }
            log.AppendLine($"\nLeft in the base: {plan.spanning} nodes crossing a tile edge, {plan.pinnedByType} pinned by what they are " +
                           $"(people, cars, loose props, pickups, systems), {plan.pinnedByRef} pinned by references across scenes, " +
                           $"{plan.pinnedByShear} by a shearing parent, {plan.pinnedByPrefab} held by a prefab; {plan.unpacked} prefab instances unpacked; {plan.outside} roots wholly outside the patch.");
            log.AppendLine($"Static batching cleared on {unbatched} objects.");
            log.AppendLine("Largest edge-crossing nodes left in the base:");
            foreach (var s in plan.spanningList.OrderByDescending(s => s.size).Take(15)) log.AppendLine($"  {s.size:0} m  {s.name}");

            // ---- save: five new scenes, never the source
            EditorSceneManager.SaveScene(source, BasePath);
            for (int i = 0; i < 2; i++) for (int j = 0; j < 2; j++) EditorSceneManager.SaveScene(tiles[i, j], TilePath(i, j));
            var scenes = EditorBuildSettings.scenes.Where(s => !s.path.StartsWith(OutDir)).ToList();
            scenes.Add(new EditorBuildSettingsScene(BasePath, true));
            for (int i = 0; i < 2; i++) for (int j = 0; j < 2; j++) scenes.Add(new EditorBuildSettingsScene(TilePath(i, j), true));
            EditorBuildSettings.scenes = scenes.ToArray();
            AssetDatabase.SaveAssets();

            File.WriteAllText($"{OutDir}/manifest.txt", log.ToString());
            AssetDatabase.ImportAsset($"{OutDir}/manifest.txt");
            Debug.Log($"[FPSKitBatch] desert stream patch built\n{log}");
        }

        // ================================================================== ground

        static Terrain MakeTileTerrain(Terrain town, Vector2 min, string path, Transform parent)
        {
            var src = town.terrainData;
            var origin = town.transform.position;
            var data = new TerrainData { heightmapResolution = TileRes };
            data.size = new Vector3(TileSize, src.size.y, TileSize);

            var heights = new float[TileRes, TileRes];
            for (int z = 0; z < TileRes; z++)
                for (int x = 0; x < TileRes; x++)
                {
                    float wx = min.x + x * TileSize / (TileRes - 1), wz = min.y + z * TileSize / (TileRes - 1);
                    float u = (wx - origin.x) / src.size.x, v = (wz - origin.z) / src.size.z;
                    heights[z, x] = src.GetInterpolatedHeight(u, v) / src.size.y;
                }
            data.SetHeights(0, 0, heights);

            data.terrainLayers = src.terrainLayers;
            int layers = src.alphamapLayers;
            data.alphamapResolution = TileSplat;
            var srcSplat = src.GetAlphamaps(0, 0, src.alphamapWidth, src.alphamapHeight);
            var splat = new float[TileSplat, TileSplat, layers];
            for (int z = 0; z < TileSplat; z++)
                for (int x = 0; x < TileSplat; x++)
                {
                    float wx = min.x + (x + 0.5f) * TileSize / TileSplat, wz = min.y + (z + 0.5f) * TileSize / TileSplat;
                    int sx = Mathf.Clamp(Mathf.FloorToInt((wx - origin.x) / src.size.x * src.alphamapWidth), 0, src.alphamapWidth - 1);
                    int sz = Mathf.Clamp(Mathf.FloorToInt((wz - origin.z) / src.size.z * src.alphamapHeight), 0, src.alphamapHeight - 1);
                    for (int l = 0; l < layers; l++) splat[z, x, l] = srcSplat[sz, sx, l];
                }
            data.SetAlphamaps(0, 0, splat);
            data.baseMapResolution = 256;
            AssetDatabase.CreateAsset(data, path);

            var go = Terrain.CreateTerrainGameObject(data);
            go.name = "Ground";
            go.transform.SetParent(parent, false);
            go.transform.position = new Vector3(min.x, origin.y, min.y);
            go.layer = town.gameObject.layer;
            go.tag = town.gameObject.tag;
            var t = go.GetComponent<Terrain>();
            t.materialTemplate = town.materialTemplate;
            t.drawInstanced = town.drawInstanced;
            t.heightmapPixelError = town.heightmapPixelError;
            t.basemapDistance = town.basemapDistance;
            t.shadowCastingMode = town.shadowCastingMode;
            t.allowAutoConnect = false;
            t.drawTreesAndFoliage = false;
            var collider = go.GetComponent<TerrainCollider>();
            var townCollider = town.GetComponent<TerrainCollider>();
            if (collider != null && townCollider != null) collider.sharedMaterial = townCollider.sharedMaterial;
            return t;
        }

        static void CutPatchHole(Terrain town, Vector2 patchMin, string path)
        {
            var copy = UnityEngine.Object.Instantiate(town.terrainData);
            int res = copy.holesResolution;
            var holes = copy.GetHoles(0, 0, res, res);
            var origin = town.transform.position;
            for (int z = 0; z < res; z++)
                for (int x = 0; x < res; x++)
                {
                    float wx = origin.x + (x + 0.5f) * copy.size.x / res, wz = origin.z + (z + 0.5f) * copy.size.z / res;
                    if (wx >= patchMin.x && wx < patchMin.x + 2 * TileSize && wz >= patchMin.y && wz < patchMin.y + 2 * TileSize)
                        holes[z, x] = false;
                }
            copy.SetHoles(0, 0, holes);
            AssetDatabase.CreateAsset(copy, path);
            town.terrainData = copy;
            var collider = town.GetComponent<TerrainCollider>();
            if (collider != null) collider.terrainData = copy;
        }

        static float EdgeGap(Terrain a, Terrain b, bool vertical, float at, float from, float to, StringBuilder log, string label)
        {
            float worst = 0f;
            for (float s = from; s <= to; s += 0.5f)
            {
                var p = vertical ? new Vector3(at, 0f, s) : new Vector3(s, 0f, at);
                float ha = a.SampleHeight(p) + a.transform.position.y;
                float hb = b.SampleHeight(p) + b.transform.position.y;
                worst = Mathf.Max(worst, Mathf.Abs(ha - hb));
            }
            log.AppendLine($"  {label}: {worst * 100f:0.000} cm");
            return worst;
        }

        // ================================================================== assignment

        static void Assign(Transform node, Vector2 patchMin, Rect patch, Plan plan)
        {
            bool pinnedHere = node.GetComponents<Component>().Any(c => c != null && IsPinned(c));
            bool pinnedBelow = pinnedHere || node.GetComponentsInChildren<Component>(true).Any(c => c != null && IsPinned(c));

            if (!pinnedBelow && TryBounds(node, out var b))
            {
                if (!Overlaps(b, patch)) { if (node.parent == null) plan.outside++; return; }
                int cell = CellOf(b, patchMin);
                if (cell >= 0) { plan.assigned[node] = cell; return; }
                if (node.childCount == 0)
                {
                    plan.spanning++;
                    plan.spanningList.Add((Path(node), Mathf.Max(b.size.x, b.size.z)));
                    return;
                }
            }
            else if (!pinnedBelow)
            {
                // Nothing to bound (an empty, a point light, an emitter): placed by where it stands.
                var p = new Vector2(node.position.x, node.position.z);
                if (!patch.Contains(p)) return;
                if (node.childCount == 0) { plan.assigned[node] = CellOfPoint(p, patchMin); return; }
            }
            else if (pinnedHere && node.childCount == 0) { plan.pinnedByType++; return; }

            // About to judge the children one by one: a prefab instance's children cannot leave it, so the instance is
            // unpacked first. Only in the base copy (saved to a new path); the desert's own scene is never saved.
            if (PrefabUtility.IsOutermostPrefabInstanceRoot(node.gameObject))
            {
                PrefabUtility.UnpackPrefabInstance(node.gameObject, PrefabUnpackMode.Completely, InteractionMode.AutomatedAction);
                plan.unpacked++;
            }

            if (pinnedHere) plan.pinnedByType++;
            else if (node.GetComponent<Renderer>() != null || node.GetComponent<Collider>() != null)
            {
                // The node's own mesh crosses an edge (or sits above something pinned): it stays, its children are judged alone.
                plan.spanning++;
                if (TryOwnBounds(node, out var own)) plan.spanningList.Add((Path(node), Mathf.Max(own.size.x, own.size.z)));
            }
            foreach (Transform child in node) Assign(child, patchMin, patch, plan);
        }

        static bool IsPinned(Component c)
        {
            if (c is Light light) return light.type == LightType.Directional;
            if (c is Rigidbody rb) return !rb.isKinematic;
            string name = c.GetType().Name;
            return PinnedTypes.Contains(name) || name.Contains("ProbeVolume");
        }

        static bool TryBounds(Transform node, out Bounds b)
        {
            b = default;
            bool any = false;
            foreach (var r in node.GetComponentsInChildren<Renderer>(true)) { if (!any) { b = r.bounds; any = true; } else b.Encapsulate(r.bounds); }
            foreach (var c in node.GetComponentsInChildren<Collider>(true)) { if (!any) { b = c.bounds; any = true; } else b.Encapsulate(c.bounds); }
            return any;
        }

        static bool TryOwnBounds(Transform node, out Bounds b)
        {
            b = default;
            bool any = false;
            foreach (var r in node.GetComponents<Renderer>()) { if (!any) { b = r.bounds; any = true; } else b.Encapsulate(r.bounds); }
            foreach (var c in node.GetComponents<Collider>()) { if (!any) { b = c.bounds; any = true; } else b.Encapsulate(c.bounds); }
            return any;
        }

        static bool Overlaps(Bounds b, Rect r) => b.max.x > r.xMin && b.min.x < r.xMax && b.max.z > r.yMin && b.min.z < r.yMax;

        /// <summary>The one tile holding all of the bounds (shrunk 5 cm for meshes laid exactly on an edge), or -1.</summary>
        static int CellOf(Bounds b, Vector2 patchMin)
        {
            const float slack = 0.05f;
            int a = CellOfPoint(new Vector2(b.min.x + slack, b.min.z + slack), patchMin, strict: true);
            int c = CellOfPoint(new Vector2(b.max.x - slack, b.max.z - slack), patchMin, strict: true);
            return a >= 0 && a == c ? a : -1;
        }

        static int CellOfPoint(Vector2 p, Vector2 patchMin, bool strict = false)
        {
            int i = Mathf.FloorToInt((p.x - patchMin.x) / TileSize), j = Mathf.FloorToInt((p.y - patchMin.y) / TileSize);
            if (i < 0 || i > 1 || j < 0 || j > 1) return strict ? -1 : Mathf.Clamp(i, 0, 1) * 2 + Mathf.Clamp(j, 0, 1);
            return i * 2 + j;
        }

        // ================================================================== references across scenes

        /// <summary>
        /// A scene cannot save a reference into another scene, so any node that points at (or is pointed at by) a node
        /// bound for another scene stays in the base, whole. Repeated until nothing changes.
        /// </summary>
        static void ResolveReferences(Scene scene, Plan plan)
        {
            var referrers = scene.GetRootGameObjects()
                .SelectMany(r => r.GetComponentsInChildren<Component>(true))
                .Where(c => c is MonoBehaviour || c is LODGroup || c is Joint || c is ParticleSystem)
                .ToList();

            // Every reference from one object in the scene to another, read once.
            var edges = new List<(Transform from, Transform to)>();
            foreach (var c in referrers)
            {
                if (c == null) continue;
                var so = new SerializedObject(c);
                var it = so.GetIterator();
                while (it.Next(true))
                {
                    if (it.propertyType != SerializedPropertyType.ObjectReference) continue;
                    var target = it.objectReferenceValue;
                    Transform tt = target is GameObject g ? g.transform : target is Component tc ? tc.transform : null;
                    if (tt == null || tt.gameObject.scene != scene || tt == c.transform) continue;
                    edges.Add((c.transform, tt));
                }
            }

            for (int pass = 0; pass < 8; pass++)
            {
                var unpin = new HashSet<Transform>();
                foreach (var (fromT, toT) in edges)
                {
                    var from = Owner(fromT, plan, out int fromCell);
                    var to = Owner(toT, plan, out int toCell);
                    if (fromCell == toCell) continue;
                    if (from != null) unpin.Add(from);
                    if (to != null) unpin.Add(to);
                }
                if (unpin.Count == 0) return;
                foreach (var t in unpin) if (plan.assigned.Remove(t)) plan.pinnedByRef++;
            }
        }

        /// <summary>The assigned node at or above <paramref name="t"/>, and its tile (-1: the base).</summary>
        static Transform Owner(Transform t, Plan plan, out int cell)
        {
            for (var p = t; p != null; p = p.parent)
                if (plan.assigned.TryGetValue(p, out cell)) return p;
            cell = -1;
            return null;
        }

        // ================================================================== small things

        static int Depth(Transform t) { int d = 0; for (var p = t.parent; p != null; p = p.parent) d++; return d; }

        static string Path(Transform t)
        {
            var s = t.name;
            for (var p = t.parent; p != null; p = p.parent) s = p.name + "/" + s;
            return s;
        }

        static bool SameMatrix(Matrix4x4 a, Matrix4x4 b)
        {
            for (int i = 0; i < 16; i++) if (Mathf.Abs(a[i] - b[i]) > 1e-3f) return false;
            return true;
        }
    }
}
#endif
